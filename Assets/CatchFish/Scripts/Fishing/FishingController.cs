using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Random = UnityEngine.Random;

/// <summary>
/// Runs the fishing minigame: descent, ascent and shooting. Gear comes from the run's
/// <see cref="FishingSessionState"/>; results go back through <see cref="FishingService"/>.
/// </summary>
public class FishingController : MonoBehaviour
{
    private const float LiftWindupSeconds = 0.10f;
    private const float LiftSeconds = 0.45f;
    private const float HookSettleSeconds = 0.38f;

    [SerializeField] private Hook hook;
    [SerializeField] private FishSpawner spawner;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private FishingSurfaceIntro surfaceIntro;
    [SerializeField] private FishingDrone drone;

    [SerializeField] private EquipmentArt equipmentArt;

    [Header("Hook speed")]
    [Tooltip("Maximum unassisted descent speed at this location, in metres per second.")]
    [Min(4.9f)] [SerializeField] private float descentSpeedCap = 11f;
    [Min(0.1f)] [SerializeField] private float ascentSpeed = 10.8f;
    [SerializeField] private DrillButton drillButton;
    [Tooltip("Time for the sinking hook to coast to a stop after contact, then reach full reel speed.")]
    [Min(0.01f)] [SerializeField] private float brakeSeconds = 0.24f;
    [Min(0.01f)] [SerializeField] private float reelUpSeconds = 0.46f;

    [Header("Camera")]
    [Tooltip("How far ahead of the hook the camera looks: below it while sinking, above it while rising.")]
    [SerializeField] private float cameraLookAhead = 3.5f;

    [Header("Shooting")]
    [Range(-20f, -0.1f)] [SerializeField] private float gravity = -2.6f;
    [Tooltip("Phase in lighter rise gravity and wider separation from 4 to 16 fish.")]
    [Range(0.1f, 1f)] [SerializeField] private float largeCatchGravityMultiplier = 0.64f;
    [Tooltip("Height a medium fish rises above the hook before spring and individual variation.")]
    [Min(0.1f)] [SerializeField] private float launchHeight = 8.5f;
    [Tooltip("Maximum distance from the center to the outer flight lanes.")]
    [SerializeField] private float launchSpreadX = 2.7f;
    [SerializeField] private float shotRadius = 0.32f;
    [Tooltip("Bomb Fish deal 3 damage in the inner half and 2 out to this radius.")]
    [Min(0.1f)] [SerializeField] private float blastRadius = 3f;

    [Header("First run")]
    [Range(0.1f, 1f)] [SerializeField] private float firstRunGravityMultiplier = 0.6f;

    private readonly List<Fish> _airborne = new List<Fish>();
    private readonly FishingShot _shot = new FishingShot();
    private readonly List<FishingShotEffect> _effects = new List<FishingShotEffect>();
    private FishingService _fishing;
    private Camera _camera;
    private FishingInput _input;
    private GunView _gun;
    private GunTrigger _trigger;
    private HookToolView _toolView;
    private bool _drilling;
    private float _entrySpeed;
    private float _turnElapsed;
    private float _fishGravity;
    private float _flightCeiling;
    private Vector3 _liftStart;
    private Vector3 _releasePoint;
    private float _liftElapsed;
    private float _settleElapsed = -1f;
    private float _lastHitTime = float.NegativeInfinity;
    private Vector2 _lastHitPosition;
    private bool _endingShooting;

    /// <summary>Raised when a fish is shot: world position and money earned (for HUD popups).</summary>
    public event Action<Vector2, int> FishShot;

    /// <summary>Raised when a shot bomb fish blows up: world position and blast radius.</summary>
    public event Action<Vector2, float> BombExploded;

    public FishingSessionState Session { get; private set; }
    public Hook Hook => hook;
    public bool IntroPlaying { get; private set; }
    public bool DronePullingFish => drone != null && drone.IsPulling;

    [Inject]
    public void Construct(FishingService fishing)
    {
        _fishing = fishing;
    }

    private void Awake()
    {
        _camera = Camera.main;
        _input = new FishingInput();
    }

    private void OnEnable() => _input.Enable();

    private void OnDisable() => _input.Disable();

    private void Start()
    {
        // The hub starts the run on the backend before loading this scene.
        Session = _fishing.Session;

        _fishGravity = gravity * (Session.IsFirstRun ? firstRunGravityMultiplier : 1f);
        cameraFollow.MinimumHalfWidth = spawner.HalfWidth + 0.25f;
        hook.ResetForRun(Session.Rod.Value);
        _toolView = new HookToolView(hook, Session.Tools, equipmentArt);
        drillButton.Init(Session.Tools, equipmentArt);
        spawner.SpawnOcean(Session.MaxDepth, !Session.IsFirstRun);
        if (surfaceIntro != null)
        {
            cameraFollow.TargetY = _camera.transform.position.y;
            hook.LineAnchor = surfaceIntro.RodTip;
            surfaceIntro.EquipRod(equipmentArt.Get(Session.Rod.Id));
            surfaceIntro.Begin(_camera, hook, spawner.HalfWidth);
            IntroPlaying = true;
        }
    }

    private void Update()
    {
        if (IntroPlaying)
        {
            if (surfaceIntro.Advance(Time.deltaTime))
            {
                hook.SetTargetX(hook.transform.position.x, spawner.HalfWidth);
                IntroPlaying = false;
            }
            _toolView.Show(false, false);
            return;
        }

        if (surfaceIntro != null)
        {
            surfaceIntro.Hover(Time.deltaTime);
        }

        if (Session.Phase == FishingPhase.Results &&
            (_settleElapsed < 0f || _settleElapsed >= HookSettleSeconds))
        {
            hook.SwayForResults(Time.unscaledDeltaTime);
        }
        else if (_settleElapsed >= 0f)
        {
            UpdateHookSettle();
        }

        switch (Session.Phase)
        {
            case FishingPhase.Descent:
                UpdateDescent();
                break;
            case FishingPhase.Ascent:
                UpdateAscent();
                break;
            case FishingPhase.Lifting:
                UpdateLift();
                break;
            case FishingPhase.Shooting:
                UpdateShooting();
                break;
        }

        var descending = Session.Phase == FishingPhase.Descent;
        _toolView.Show(descending, _drilling);
        drillButton.Show(descending, _drilling);
        UpdateCamera();
    }

    // ---------- Descent: sink and dodge ----------

    // Speed depends on water depth alone. A longer line only extends the playable range.
    public float DescentSpeedAt(float depth)
    {
        var speed = depth < 50f ? Mathf.Lerp(4.9f, 7f, depth / 50f) :
            depth < 150f ? 7f + (depth - 50f) * 0.03f : 10f + (depth - 150f) * 0.02f;
        return Mathf.Min(speed, descentSpeedCap);
    }

    private void UpdateDescent()
    {
        Steer();
        var powered = Session.Tools.Advance(Time.deltaTime, _input.DrillHeld);
        _drilling = powered > 0f;
        if (powered > 0f)
        {
            Sink(powered, true);
        }

        // Split a frame at fuel exhaustion so a last drop cannot drill through a whole frame of fish.
        if (powered < Time.deltaTime && Session.Phase == FishingPhase.Descent)
        {
            Sink(Time.deltaTime - powered, false);
        }
    }

    private void Sink(float seconds, bool drilling)
    {
        _entrySpeed = drilling ? HookTools.DrillSpeed : DescentSpeedAt(hook.Depth);
        hook.Move(-_entrySpeed, Session.MaxDepth, seconds);
        spawner.Swim(seconds, hook.transform.position, true);

        // Removing the current fish shifts the next one into its place.
        for (var i = 0; i < spawner.AllFish.Count; i++)
        {
            var fish = spawner.AllFish[i];
            if (fish.State != FishState.Swimming || !hook.IsTouching(fish))
            {
                continue;
            }

            var contact = Session.Tools.OnContact(drilling, fish.Type.IsKind(FishKinds.Shark));
            if (contact == HookTools.Contact.Shark)
            {
                SharkBite(fish);
                return;
            }
            if (contact == HookTools.Contact.Catch)
            {
                Catch(fish);
                BeginAscent();
                return;
            }
            if (contact == HookTools.Contact.Pass) continue;

            if (contact == HookTools.Contact.Zap)
            {
                _toolView.Discharge();
            }
            PlayImpact(fish.Position, true, true, contact == HookTools.Contact.Zap);
            fish.PlayShotExit(hook.transform.position);
            spawner.Remove(fish, Fish.ShotExitSeconds);
            i--;
        }

        if (hook.Depth >= Session.MaxDepth)
        {
            BeginAscent();
        }
    }

    /// <summary>An eel shocks the fish already on the hook.</summary>
    private void Catch(Fish fish)
    {
        if (fish.Type.IsKind(FishKinds.Eel))
        {
            foreach (var caught in hook.Caught)
            {
                caught.Shock();
            }
        }

        hook.TryCatch(fish);
    }

    /// <summary>The shark takes the hook with the whole catch. Previous earnings are safe.</summary>
    private void SharkBite(Fish shark)
    {
        Session.BittenBy = shark.Type.Id;
        Session.DepthReached = Mathf.Max(Session.DepthReached, hook.Depth);
        Session.Caught = hook.Caught.Count;
        Session.Lost += hook.Caught.Count;
        FinishRun();
    }

    private void BeginAscent()
    {
        _turnElapsed = 0f;
        Session.DepthReached = hook.Depth;
        Session.Caught = hook.Caught.Count;
        Session.Phase = FishingPhase.Ascent;
    }

    // ---------- Ascent: rise and catch ----------

    private float ReelSpeedAt(float seconds)
    {
        if (seconds < brakeSeconds)
        {
            return Mathf.SmoothStep(-_entrySpeed, 0f, seconds / brakeSeconds);
        }

        return Mathf.SmoothStep(0f, ascentSpeed, (seconds - brakeSeconds) / reelUpSeconds);
    }

    private void UpdateAscent()
    {
        Steer();
        // Sample halfway through this frame so the stopping distance also holds at low frame rates.
        hook.Move(ReelSpeedAt(_turnElapsed + Time.deltaTime * 0.5f), Session.MaxDepth, Time.deltaTime);
        _turnElapsed += Time.deltaTime;
        Session.DepthReached = Mathf.Max(Session.DepthReached, hook.Depth);
        spawner.Swim(Time.deltaTime, hook.transform.position, true);

        foreach (var fish in spawner.AllFish)
        {
            if (fish.State != FishState.Swimming || !hook.IsTouching(fish))
            {
                continue;
            }

            if (fish.Type.IsKind(FishKinds.Shark))
            {
                SharkBite(fish);
                return;
            }

            Catch(fish);
        }

        Session.Caught = hook.Caught.Count;

        if (hook.transform.position.y >= 0f)
        {
            hook.SetDepth(0f);
            _liftStart = hook.transform.position;
            _releasePoint = surfaceIntro != null
                ? surfaceIntro.GetCatchReleasePoint()
                : _liftStart + Vector3.up * 3f;
            _liftElapsed = 0f;
            Session.Phase = FishingPhase.Lifting;
        }
    }

    // ---------- Lift the catch above the fisherman before releasing it ----------

    private void UpdateLift()
    {
        _liftElapsed += Time.deltaTime;
        var windup = Mathf.SmoothStep(0f, 1f, _liftElapsed / LiftWindupSeconds);
        var progress = Mathf.Clamp01((_liftElapsed - LiftWindupSeconds) / LiftSeconds);
        var lift = Mathf.SmoothStep(0f, 1f, progress);
        if (surfaceIntro != null)
        {
            surfaceIntro.LiftRod(windup, lift);
        }

        // Caught fish are parented to the hook, so they arrive at the apex with it.
        hook.transform.position = Vector3.Lerp(_liftStart, _releasePoint, lift);
        spawner.Swim(Time.deltaTime, hook.transform.position, false);
        if (progress >= 1f)
        {
            BeginShooting();
        }
    }

    private void UpdateHookSettle()
    {
        _settleElapsed = Mathf.Min(_settleElapsed + Time.deltaTime, HookSettleSeconds);
        var progress = Mathf.SmoothStep(0f, 1f, _settleElapsed / HookSettleSeconds);
        var rest = surfaceIntro != null
            ? surfaceIntro.SettleRod(progress)
            : _liftStart;
        hook.transform.position = Vector3.Lerp(_releasePoint, rest, progress);
    }

    // ---------- Shooting: release the catch and let the player tap the fish ----------

    private void BeginShooting()
    {
        _trigger = new GunTrigger(Session.Gun, _input.IsPressing);
        _gun = new GameObject("Equipped gun").AddComponent<GunView>();
        _gun.Init(_camera, Session.Gun, equipmentArt);
        LaunchCatch();
        _settleElapsed = 0f;
        Session.Phase = FishingPhase.Shooting;
    }

    private void LaunchCatch()
    {
        _airborne.Clear();
        _airborne.AddRange(hook.Caught);
        var count = _airborne.Count;
        var height = launchHeight * Session.Spring.Value;
        var separation = Mathf.InverseLerp(4f, 16f, count);
        var acceleration = _fishGravity * Mathf.Lerp(1f, largeCatchGravityMultiplier, separation);
        var variation = Mathf.Lerp(0.15f, 0.2f, separation);
        var spacing = 2f * launchSpreadX / Mathf.Max(1, count - 1);
        var jitter = Mathf.Min(0.18f, spacing * 0.3f);
        var sign = Random.value < 0.5f ? -1f : 1f;
        for (var i = 0; i < count; i++)
        {
            // Mix the catch order so a school doesn't always occupy consecutive lanes.
            var pick = Random.Range(i, count);
            var fish = _airborne[pick];
            _airborne[pick] = _airborne[i];
            _airborne[i] = fish;

            var x = count == 1 ? Random.Range(-0.5f, 0.5f) * launchSpreadX
                : -launchSpreadX + i * spacing + Random.Range(-jitter, jitter);
            // Alternate higher and lower arcs to separate neighbors, even within one species.
            fish.LaunchToLane(x, height, acceleration, 1f + sign * Random.Range(0.03f, variation),
                separation, _fishGravity);
            sign = -sign;
        }
    }

    private void UpdateShooting()
    {
        spawner.Swim(Time.deltaTime, hook.transform.position, false);

        var aim = ScreenToWorld(_input.PointerScreenPosition);
        var fire = _trigger.Advance(Time.deltaTime, _input.PressedThisFrame, _input.IsPressing, out var spread);
        _gun.Aim(aim, spread, _input.IsPressing || fire);
        if (_airborne.Count > 0 && fire)
        {
            _gun.Fire();
            Shoot(aim + Random.insideUnitCircle * spread);
        }

        var stolen = drone != null ? drone.UpdateCapture(_airborne, Time.deltaTime) : null;
        if (stolen != null)
        {
            _airborne.Remove(stolen);
            spawner.Remove(stolen);
            Session.Lost++;
            Session.StolenByDrone = true;
        }

        // Fish that fall back into the water are lost.
        for (var i = _airborne.Count - 1; i >= 0; i--)
        {
            var fish = _airborne[i];
            if (fish.HasFallenIntoWater)
            {
                Session.Lost++;
                _airborne.RemoveAt(i);
                spawner.Remove(fish);
            }
        }

        if (_airborne.Count != 0)
        {
            return;
        }

        if (!_endingShooting)
        {
            _endingShooting = true;
            if (drone != null)
            {
                drone.DepartIfVisible(_camera);
            }
            if (drone != null && drone.IsDeparting)
            {
                cameraFollow.TargetY = _camera.transform.position.y;
            }
        }

        if ((drone == null || !drone.IsDeparting) && Time.time - _lastHitTime >= FishingShotEffect.Duration)
        {
            FinishRun();
        }
    }

    private void Shoot(Vector2 point)
    {
        var hits = _shot.Resolve(_airborne, Session.Gun, _gun.AimOrigin, point, shotRadius, blastRadius);
        if (hits.Count == 0)
        {
            PlayImpact(point, false);
            return;
        }

        _lastHitTime = Time.time;
        _lastHitPosition = hits[0].Target.Position;
        cameraFollow.Shake((hits[0].Lethal ? 0.024f : 0.014f) * Session.Gun.Damage);
        for (var i = 0; i < hits.Count; i++)
        {
            var hit = hits[i];
            var target = hit.Target;
            if (hit.Lethal && target.Type.IsKind(FishKinds.Bomb))
            {
                PlayImpact(target.Position, true, true, explosionRadius: blastRadius);
                BombExploded?.Invoke(target.Position, blastRadius);
            }
            else if (!hit.FromBlast)
            {
                PlayImpact(hit.Point, true, hit.Lethal, target.Type.Id == "f11");
            }

            if (!hit.Lethal)
            {
                continue;
            }

            var value = Session.RecordKill(target.Type, target.IsShocked);
            if (value != 0)
            {
                FishShot?.Invoke(target.Position, value);
            }
            _airborne.Remove(target);
            target.PlayShotExit(hit.Point);
            spawner.Remove(target, Fish.ShotExitSeconds);
        }
    }

    // Reuse the short-lived bursts so holding the trigger stops allocating after a few shots.
    private void PlayImpact(Vector2 point, bool hit, bool lethal = false, bool armored = false, float explosionRadius = 0f)
    {
        foreach (var effect in _effects)
        {
            if (!effect.gameObject.activeSelf)
            {
                effect.Play(point, hit, lethal, armored, explosionRadius);
                return;
            }
        }

        var burst = FishingShotEffect.Create(transform);
        _effects.Add(burst);
        burst.Play(point, hit, lethal, armored, explosionRadius);
    }

    private void FinishRun()
    {
        if (_gun != null)
        {
            // Let the last muzzle flash and report play, even for a single-fish catch.
            _gun.Hide();
        }
        spawner.Clear();
        _ = _fishing.CompleteRunAsync();
    }

    // ---------- Input ----------

    /// <summary>Hook follows the finger/mouse while held; A/D, arrows or a gamepad stick also work.</summary>
    private void Steer()
    {
        if (_input.ReadHookInput(drillButton, out var pointer))
        {
            hook.SetTargetX(ScreenToWorld(pointer).x, spawner.HalfWidth);
            return;
        }

        var axis = _input.SteerAxis;
        if (Mathf.Abs(axis) > 0.1f)
        {
            hook.SetTargetX(hook.transform.position.x + axis, spawner.HalfWidth);
        }
        else if (_input.SteerReleasedThisFrame)
        {
            // Stop where we are instead of drifting to the last target.
            hook.SetTargetX(hook.transform.position.x, spawner.HalfWidth);
        }
    }

    private Vector2 ScreenToWorld(Vector2 screenPosition) => _camera.ScreenToWorldPoint(screenPosition);

    // ---------- Camera ----------

    private void UpdateCamera()
    {
        switch (Session.Phase)
        {
            case FishingPhase.Descent:
                // Hook in the upper part of the screen so the player sees the fish they're sinking into.
                cameraFollow.TargetY = hook.transform.position.y - cameraLookAhead;
                break;
            case FishingPhase.Ascent:
                // Reverse the look-ahead with the hook instead of jumping to the opposite side.
                cameraFollow.TargetY = hook.transform.position.y +
                    Mathf.SmoothStep(-cameraLookAhead, cameraLookAhead, _turnElapsed / (brakeSeconds + reelUpSeconds));
                break;
            case FishingPhase.Lifting:
                cameraFollow.TargetY = cameraLookAhead;
                break;
            case FishingPhase.Shooting:
                if (drone == null || !drone.IsDeparting)
                {
                    FrameCatch();
                }
                break;
            default:
                // Boat in the lower half, like the hub used to show it.
                cameraFollow.TargetY = 2.5f;
                break;
        }
    }

    private void FrameCatch()
    {
        if (_airborne.Count == 0)
        {
            cameraFollow.TargetY = Mathf.Max(2f, _lastHitPosition.y);
            return;
        }

        var beamHeight = float.NegativeInfinity;
        var highest = float.NegativeInfinity;
        var top = float.NegativeInfinity;
        var bottom = float.PositiveInfinity;
        foreach (var fish in _airborne)
        {
            highest = Mathf.Max(highest, fish.FlightAltitude);
            if (fish.InTractorBeam)
            {
                beamHeight = fish.Position.y;
            }
            // Use uncompressed altitude to avoid feedback from the soft ceiling.
            var y = Mathf.Max(0f, fish.FlightAltitude + fish.VerticalSpeed * cameraFollow.SmoothTime);
            bottom = Mathf.Min(bottom, y);
            top = Mathf.Max(top, y);
        }

        // The lowest target has the shortest deadline. Keep it above the gun, even
        // when a boosted light fish is more than a screen above the water.
        var halfHeight = _camera.orthographicSize;
        var viewY = _camera.transform.position.y;
        // Fit the high part of the catch into the available space together. Ease the
        // ceiling down when the top fish is shot so the others don't jump in its place.
        _flightCeiling = Mathf.Max(highest, _flightCeiling - 6f * Time.deltaTime);
        var start = viewY - halfHeight * 0.34f;
        var room = halfHeight * 1.04f;
        var span = Mathf.Max(0f, _flightCeiling - start);
        var scale = room / Mathf.Max(room, span);
        foreach (var fish in _airborne)
        {
            fish.FrameFlight(start, scale, viewY, halfHeight);
        }

        var center = (top + bottom) * 0.5f - halfHeight * 0.1f;
        var framed = Mathf.Min(center, bottom + halfHeight * 0.5f);
        // The beam owns its target's transform. Keep the rescue visible during the pull.
        framed = Mathf.Max(framed, beamHeight - halfHeight * 0.72f);
        // Losing the low fish can move the desired center by an entire screen.
        // Ease back up to the remaining catch; falling fish always take priority.
        var climbLimit = _camera.transform.position.y + halfHeight * 0.25f;
        cameraFollow.TargetY = Mathf.Max(2f, Mathf.Min(framed, climbLimit));
    }
}
