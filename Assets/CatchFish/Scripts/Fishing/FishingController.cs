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
    [SerializeField] private Hook hook;
    [SerializeField] private FishSpawner spawner;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private Transform surface;
    [SerializeField] private FishingDrone drone;

    [Header("Descent")]
    [SerializeField] private float hitSlowdownSeconds = 0.5f;
    [Range(0f, 1f)] [SerializeField] private float hitSlowdownFactor = 0.35f;

    [Header("Ascent")]
    [SerializeField] private float ascentSpeedMultiplier = 1.6f;

    private const float LiftWindupSeconds = 0.10f;
    private const float LiftSeconds = 0.45f;
    private const float HookSettleSeconds = 0.38f;

    [Header("Camera")]
    [Tooltip("How far ahead of the hook the camera looks: below it while sinking, above it while rising.")]
    [SerializeField] private float cameraLookAhead = 3.5f;

    [Header("Shooting")]
    [SerializeField] private float gravity = -5f;
    [SerializeField] private float launchSpeedMin = 6f;
    [SerializeField] private float launchSpeedMax = 12f;
    [Tooltip("Horizontal spread over the flight, applied as velocity so fish leave the hook without teleporting.")]
    [SerializeField] private float launchSpreadX = 1.2f;
    [SerializeField] private float shotRadius = 0.45f;

    [Header("First run")]
    [Range(0.1f, 1f)] [SerializeField] private float firstRunLineSpeedMultiplier = 0.7f;
    [Range(0.1f, 1f)] [SerializeField] private float firstRunGravityMultiplier = 0.6f;

    private readonly List<Fish> _airborne = new List<Fish>();
    private FishingService _fishing;
    private Camera _camera;
    private FishingInput _input;
    private FishingSurfaceIntro _surfaceIntro;
    private float _slowdownLeft;
    private float _lineSpeed;
    private float _fishGravity;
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

        _slowdownLeft = 0f;
        _lineSpeed = Session.ReelSpeed * (Session.IsFirstRun ? firstRunLineSpeedMultiplier : 1f);
        _fishGravity = gravity * (Session.IsFirstRun ? firstRunGravityMultiplier : 1f);
        hook.ResetForRun(Session.Durability, Session.Capacity);
        spawner.SpawnOcean(Session.MaxDepth, !Session.IsFirstRun);
        _surfaceIntro = surface != null ? surface.GetComponent<FishingSurfaceIntro>() : null;
        if (_surfaceIntro != null)
        {
            cameraFollow.TargetY = _camera.transform.position.y;
            hook.LineAnchor = _surfaceIntro.RodTip;
            _surfaceIntro.Begin(_camera, hook, spawner.HalfWidth);
            IntroPlaying = true;
        }
    }

    private void Update()
    {
        if (IntroPlaying)
        {
            if (_surfaceIntro.Advance(Time.deltaTime))
            {
                hook.SetTargetX(hook.transform.position.x, spawner.HalfWidth);
                IntroPlaying = false;
            }
            return;
        }

        if (_surfaceIntro != null)
        {
            _surfaceIntro.Hover(Time.deltaTime);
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

        UpdateCamera();
    }

    // ---------- Descent: sink and dodge ----------

    private void UpdateDescent()
    {
        Steer();

        var speed = _lineSpeed;
        if (_slowdownLeft > 0f)
        {
            speed *= hitSlowdownFactor;
            _slowdownLeft -= Time.deltaTime;
        }

        hook.Move(-speed);
        spawner.Swim(Time.deltaTime, hook.transform.position, true);

        foreach (var fish in spawner.AllFish)
        {
            if (fish.State != FishState.Swimming || fish.HasHitHook || !hook.IsHitBy(fish))
            {
                continue;
            }

            if (fish.Type.IsKind(FishKinds.Shark))
            {
                SharkBite(fish);
                return;
            }

            fish.HasHitHook = true;
            if (!hook.AbsorbHit())
            {
                // Out of durability: this fish gets hooked and we start reeling in.
                Catch(fish);
                BeginAscent();
                return;
            }

            _slowdownLeft = hitSlowdownSeconds;
        }

        if (hook.Depth >= Session.MaxDepth)
        {
            hook.SetDepth(Session.MaxDepth);
            BeginAscent();
        }
    }

    /// <summary>An eel shocks the fish already on the hook.</summary>
    private void Catch(Fish fish)
    {
        if (hook.IsFull)
        {
            return;
        }

        if (fish.Type.IsKind(FishKinds.Eel))
        {
            foreach (var caught in hook.Caught)
            {
                caught.Shock();
            }
        }

        hook.TryCatch(fish);
    }

    /// <summary>The shark takes the hook with the whole catch, and the run ends with a fine.</summary>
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
        Session.DepthReached = hook.Depth;
        Session.Phase = FishingPhase.Ascent;
    }

    // ---------- Ascent: rise and catch ----------

    private void UpdateAscent()
    {
        Steer();
        hook.Move(_lineSpeed * ascentSpeedMultiplier);
        spawner.Swim(Time.deltaTime, hook.transform.position, true);

        foreach (var fish in spawner.AllFish)
        {
            if (fish.State != FishState.Swimming)
            {
                continue;
            }

            // A shark bites a full hook too.
            if (fish.Type.IsKind(FishKinds.Shark))
            {
                if (hook.IsHitBy(fish))
                {
                    SharkBite(fish);
                    return;
                }

                continue;
            }

            if (!hook.IsFull && hook.CanCatch(fish))
            {
                Catch(fish);
            }
        }

        Session.Caught = hook.Caught.Count;

        if (hook.transform.position.y >= 0f)
        {
            hook.SetDepth(0f);
            _liftStart = hook.transform.position;
            _releasePoint = _surfaceIntro != null
                ? _surfaceIntro.GetCatchReleasePoint()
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
        if (_surfaceIntro != null)
        {
            _surfaceIntro.LiftRod(windup, lift);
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
        var rest = _surfaceIntro != null
            ? _surfaceIntro.SettleRod(progress)
            : _liftStart;
        hook.transform.position = Vector3.Lerp(_releasePoint, rest, progress);
    }

    // ---------- Shooting: release the catch and let the player tap the fish ----------

    private void BeginShooting()
    {
        _settleElapsed = 0f;
        _airborne.Clear();
        var downwardAcceleration = Mathf.Max(0.01f, -_fishGravity);
        foreach (var fish in hook.Caught)
        {
            var from = fish.Position;
            var speed = Random.Range(launchSpeedMin, launchSpeedMax);
            // The fish now start above the surface. Include that height when aiming the spread.
            var flightSeconds = (speed + Mathf.Sqrt(speed * speed +
                2f * downwardAcceleration * Mathf.Max(0f, from.y))) / downwardAcceleration;
            var limit = Mathf.Max(0f, spawner.HalfWidth - fish.Radius);
            var targetX = Mathf.Clamp(from.x + Random.Range(-launchSpreadX, launchSpreadX), -limit, limit);
            var velocity = new Vector2((targetX - from.x) / flightSeconds, speed);
            fish.Launch(from, velocity, _fishGravity);
            _airborne.Add(fish);
        }

        Session.Phase = FishingPhase.Shooting;
    }

    private void UpdateShooting()
    {
        spawner.Swim(Time.deltaTime, hook.transform.position, false);
        if (_airborne.Count > 0 && WasShootPressed(out var point))
        {
            Shoot(point);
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
            drone?.DepartIfVisible(_camera);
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
        Fish target = null;
        var bestDistance = float.MaxValue;
        foreach (var fish in _airborne)
        {
            var distance = Vector2.Distance(fish.Position, point);
            if (distance <= shotRadius + fish.Radius && distance < bestDistance)
            {
                target = fish;
                bestDistance = distance;
            }
        }

        if (target == null)
        {
            FishingShotEffect.Play(transform, point, false);
            return;
        }

        var lethal = target.TryShoot();
        _lastHitTime = Time.time;
        _lastHitPosition = target.Position;
        var impact = Vector2.Lerp(target.Position, point, 0.28f);
        FishingShotEffect.Play(transform, impact, true, lethal);
        cameraFollow.Shake(lethal ? 0.075f : 0.050f);
        if (!lethal)
        {
            return;
        }

        var type = target.Type;
        var value = target.IsShocked ? type.Value / 2 : type.Value;
        Session.Shot++;
        Session.Earnings += value;
        Add(Session.ShotFish, type.Id);
        if (target.IsShocked)
        {
            Add(Session.ShockedFish, type.Id);
        }

        FishShot?.Invoke(target.Position, value);

        _airborne.Remove(target);
        target.PlayShotExit(point);
        spawner.Remove(target, Fish.ShotExitSeconds);

        if (type.IsKind(FishKinds.Bomb))
        {
            Explode(target.Position);
        }
    }

    /// <summary>Blows up the airborne fish within half the screen width; they pay nothing.</summary>
    private void Explode(Vector2 center)
    {
        var radius = _camera.orthographicSize * _camera.aspect;
        for (var i = _airborne.Count - 1; i >= 0; i--)
        {
            var fish = _airborne[i];
            if (Vector2.Distance(fish.Position, center) <= radius + fish.Radius)
            {
                Session.Destroyed++;
                _airborne.RemoveAt(i);
                fish.PlayShotExit(center);
                spawner.Remove(fish, Fish.ShotExitSeconds);
            }
        }

        BombExploded?.Invoke(center, radius);
    }

    private static void Add(Dictionary<string, int> counts, string id)
    {
        counts.TryGetValue(id, out var count);
        counts[id] = count + 1;
    }

    private void FinishRun()
    {
        spawner.Clear();
        _ = _fishing.CompleteRunAsync();
    }

    // ---------- Input ----------

    /// <summary>Hook follows the finger/mouse while held; A/D, arrows or a gamepad stick also work.</summary>
    private void Steer()
    {
        if (_input.IsPressing)
        {
            hook.SetTargetX(ScreenToWorld(_input.PointerScreenPosition).x, spawner.HalfWidth);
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

    private bool WasShootPressed(out Vector2 worldPoint)
    {
        if (_input.PressedThisFrame)
        {
            worldPoint = ScreenToWorld(_input.PointerScreenPosition);
            return true;
        }

        worldPoint = default;
        return false;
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
                // Hook in the lower part of the screen so the player sees the fish they're rising into.
                cameraFollow.TargetY = hook.transform.position.y + cameraLookAhead;
                break;
            case FishingPhase.Lifting:
                cameraFollow.TargetY = cameraLookAhead;
                break;
            case FishingPhase.Shooting:
                if (drone == null || !drone.IsDeparting)
                {
                    cameraFollow.TargetY = Mathf.Max(2f, _airborne.Count > 0 ? AverageAirborneHeight() : _lastHitPosition.y);
                }
                break;
            default:
                // Boat in the lower half, like the hub used to show it.
                cameraFollow.TargetY = 2.5f;
                break;
        }
    }

    private float AverageAirborneHeight()
    {
        if (_airborne.Count == 0)
        {
            return 0f;
        }

        var sum = 0f;
        foreach (var fish in _airborne)
        {
            sum += fish.Position.y;
        }

        return sum / _airborne.Count;
    }
}
