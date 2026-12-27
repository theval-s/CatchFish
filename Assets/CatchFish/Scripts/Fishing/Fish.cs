using UnityEngine;

public enum FishState
{
    Swimming,
    Hooked,
    Airborne,
    Shot,
}

/// <summary>
/// A single fish. Swims left/right and wraps around the screen edges; after the catch
/// is thrown into the air it flies on a simple gravity arc.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Fish : MonoBehaviour
{
    [Header("Hooked pose")]
    [Tooltip("Seconds to ease into the hanging pose and react to hook movement.")]
    [SerializeField] private float hookedSmoothTime = 0.18f;
    [Tooltip("Maximum randomized resting tilt away from head-up, in degrees.")]
    [SerializeField] private float restingTilt = 10f;
    [Tooltip("Gentle sway amplitude in degrees; each fish has its own phase and frequency.")]
    [SerializeField] private float swayAngle = 5f;
    [Tooltip("Sway frequency range in cycles per second.")]
    [SerializeField] private Vector2 swayFrequency = new Vector2(0.4f, 0.7f);
    [Tooltip("Degrees of trailing lean per world unit per second of horizontal hook movement.")]
    [SerializeField] private float dragLean = 4f;
    [Tooltip("Maximum trailing lean in degrees.")]
    [SerializeField] private float maxDragLean = 23f;

    [Header("Airborne pose")]
    [Tooltip("Angular speed range in degrees per second; direction is chosen once per launch.")]
    [SerializeField] private Vector2 tumbleSpeed = new Vector2(25f, 55f);

    private float _direction;
    private float _halfWidth;
    private Vector2 _velocity;
    private float _gravity;
    private float _fallGravity;
    private float _altitude;
    private float _compressionStart;
    private float _heightScale = 1f;
    private float _lowerEdge = float.NegativeInfinity;
    private float _lowerMargin;
    private float _launchHeightFactor;
    private float _riseTimeFactor;
    private float _naturalRiseSpeed;
    private readonly FishSwimmingBehavior _swimming = new FishSwimmingBehavior();
    private readonly FishArmor _armor = new FishArmor();
    private SpriteRenderer _renderer;
    private Vector3 _baseScale;
    private Vector2 _bodyCenter;
    private Vector2 _bodyRadii;
    private Vector2 _swimStep;
    private Color _baseColor;
    private float _originY;
    private float _minY;
    private float _maxY;
    private float _wrapSpan;
    private float _radiusScale = 1f;
    private float _damageFlash;
    private float _tractorScale = 1f;
    // What the renderer and scale currently show, so Swim only writes them when the pose changes.
    private FishSwimPhase _shownPhase;
    private bool _flipped;
    private Vector2 _mouthPosition;
    private float _headUpAngle;
    private Transform _hook;
    private Vector3 _hookOffset;
    private Vector3 _previousHookPosition;
    private float _hookedAngle;
    private float _hookedAngleVelocity;
    private float _restingAngle;
    private float _swayPhase;
    private float _swayFrequency;
    private float _angularVelocity;
    private float _shotFadeElapsed;
    private Vector3 _shotScale;

    public const float ShotExitSeconds = 0.24f;
    private const float HorizontalDrag = 1.75f;
    private const float MaxFallSpeed = 5.6f;
    private const float MaxBounceHeight = 1.6f;

    public FishType Type { get; private set; }
    public FishState State { get; private set; }
    public float Radius => Type.Size * 0.5f * _radiusScale;
    public Vector2 Position => transform.position;
    public float VerticalSpeed => _velocity.y;
    public bool InTractorBeam { get; private set; }
    public float FlightAltitude => State == FishState.Airborne && _gravity < 0f ? _altitude : Position.y;
    public int HitsLeft => _armor.HitsLeft;

    /// <summary>Shocked by an eel hooked after it: pays half.</summary>
    public bool IsShocked { get; private set; }

    /// <summary>True once an airborne fish falls back into the water.</summary>
    public bool HasFallenIntoWater => State == FishState.Airborne && _velocity.y < 0f && FlightAltitude < 0f;

    private void Update()
    {
        if (State == FishState.Shot)
        {
            _shotFadeElapsed += Time.deltaTime;
            var progress = Mathf.Clamp01(_shotFadeElapsed / ShotExitSeconds);
            transform.position += (Vector3)(_velocity * Time.deltaTime);
            transform.Rotate(0f, 0f, _angularVelocity * Time.deltaTime);
            transform.localScale = _shotScale * Mathf.Lerp(1.08f, 0.42f, progress);
            _renderer.color = new Color(1f, 0.79f, 0.46f, 1f - progress * progress);
            return;
        }

        if (State == FishState.Airborne)
        {
            Fly(Time.deltaTime);
            if (_damageFlash > 0f)
            {
                _damageFlash -= Time.deltaTime;
                if (_damageFlash <= 0f)
                {
                    // The impact flash is over: back to the lasting damage look.
                    _damageFlash = 0f;
                    ApplyDamageVisual();
                }
            }
        }
    }

    private void LateUpdate() => UpdateHookedPose(Time.deltaTime);

    /// <summary>Called once, right after the spawner instantiates the fish. Fish aren't pooled.</summary>
    public void Init(FishType type, FishSkin skin, float direction, float halfWidth,
        FishBehaviorSettings behavior = null)
    {
        Type = type;
        _direction = direction < 0f ? -1f : 1f;
        _halfWidth = halfWidth;
        State = FishState.Swimming;
        _mouthPosition = skin.MouthPosition;
        _headUpAngle = skin.HeadUpAngle;
        behavior = behavior ?? new FishBehaviorSettings();
        _launchHeightFactor = behavior.LaunchHeightFactor;
        _riseTimeFactor = behavior.RiseTimeFactor;
        _armor.Reset(behavior.AirborneHits);
        _swimming.Reset(behavior, _direction, () => Random.value);
        _originY = transform.position.y;
        // Reserve the largest body radius so inflation cannot cross the surface/depth limits.
        var depthRadius = Radius * (behavior.Pattern == FishSwimPattern.Inflation ? behavior.InflatedScale : 1f);
        _maxY = -Mathf.Max(0f, type.MinDepth) - depthRadius;
        _minY = -Mathf.Max(type.MinDepth, type.MaxDepth) + depthRadius;
        if (_minY > _maxY)
        {
            _minY = _maxY = -Mathf.Max(0f, (type.MinDepth + type.MaxDepth) * 0.5f);
        }
        _originY = Mathf.Clamp(_originY, _minY, _maxY);
        var position = transform.position;
        position.y = _originY;
        transform.position = position;

        _renderer = GetComponent<SpriteRenderer>();
        if (skin.sprite != null)
        {
            // Real art keeps its own proportions (see FishSkin.sprite).
            _renderer.sprite = skin.sprite;
            _baseScale = Vector3.one * type.Size;
        }
        else
        {
            // The prefab's placeholder square, stretched into a fish shape.
            _baseScale = new Vector3(type.Size * 1.5f, type.Size, 1f);
        }

        var bounds = skin.sprite != null ? skin.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
        _bodyCenter = (Vector2)bounds.min + Vector2.Scale(skin.Body.center, bounds.size);
        _bodyRadii = Vector2.Scale(skin.Body.size, bounds.extents);
        _swimStep = Vector2.zero;
        _baseColor = skin.color;
        // Art faces right; fish swimming left are mirrored.
        ShowBasePose(_direction < 0f);
        var spriteHalfWidth = _renderer.sprite == null ? type.Size * 0.75f
            : _renderer.sprite.bounds.extents.x * _baseScale.x;
        // Keep wide canvases fully offscreen before wrapping, including the largest cue pose.
        var maxScale = behavior.Pattern == FishSwimPattern.Inflation ? behavior.InflatedScale : 1.08f;
        _wrapSpan = Mathf.Max(0.01f, _halfWidth + Mathf.Max(Radius, spriteHalfWidth) * maxScale);
    }

    /// <summary>Sweep the bend against the swimming body, accounting for both objects' motion.</summary>
    public bool TouchesHook(Vector2 bend, Vector2 hookStep, float radius)
    {
        var scale = (Vector2)transform.localScale;
        var reach = Vector2.Scale(_bodyRadii, scale) + Vector2.one * radius;
        var center = _bodyCenter;
        if (_flipped)
        {
            center.x = -center.x;
        }

        // In the ellipse's unit circle, the nearest point of the relative path decides contact.
        var end = (bend - Position - Vector2.Scale(center, scale)) / reach;
        var step = (hookStep - _swimStep) / reach;
        var t = step.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(end, step) / step.sqrMagnitude) : 0f;
        return (end - step * t).sqrMagnitude <= 1f;
    }

    public void AttachToHook(Transform hook, Vector3 localOffset, float fanAngle = 0f)
    {
        CancelSwimming();
        State = FishState.Hooked;
        _hook = hook;
        _hookOffset = localOffset;
        _previousHookPosition = hook.TransformPoint(localOffset);
        _hookedAngle = transform.eulerAngles.z;
        _hookedAngleVelocity = 0f;
        var headUp = _renderer.flipX ? -_headUpAngle : _headUpAngle;
        if (_renderer.flipY)
        {
            headUp = 180f - headUp;
        }
        _restingAngle = headUp + fanAngle + Random.Range(-restingTilt, restingTilt);
        _swayPhase = Random.Range(0f, Mathf.PI * 2f);
        _swayFrequency = Random.Range(swayFrequency.x, swayFrequency.y);
        transform.SetParent(hook, true);
        PinMouth(_previousHookPosition);
    }

    public void Launch(Vector2 from, Vector2 velocity, float gravity)
    {
        CancelSwimming();
        State = FishState.Airborne;
        _renderer.sortingOrder = 8;
        transform.SetParent(null, true);
        _hook = null;
        transform.position = from;
        _altitude = from.y;
        InTractorBeam = false;
        _heightScale = 1f;
        _lowerEdge = float.NegativeInfinity;
        _velocity = velocity;
        _naturalRiseSpeed = Mathf.Max(0f, velocity.y);
        _gravity = _fallGravity = gravity;
        _tractorScale = 1f;
        _angularVelocity = Random.Range(tumbleSpeed.x, tumbleSpeed.y) * (Random.value < 0.5f ? -1f : 1f);
    }

    /// <summary>Fan out from the hook and rise by the requested height, adjusted for this species.</summary>
    public void LaunchToLane(float targetX, float height, float gravity, float variation,
        float separation = 1f, float fallGravity = -2.6f)
    {
        var from = Position;
        // Solve for rise acceleration from h = -a*t²/2. Individual height variation and
        // springs stretch the rise time by sqrt(height), without changing acceleration.
        var timeFactor = Mathf.Lerp(Mathf.Sqrt(_launchHeightFactor), _riseTimeFactor, separation);
        var acceleration = gravity * _launchHeightFactor / (timeFactor * timeFactor);
        var speed = Mathf.Sqrt(-2f * acceleration * height * _launchHeightFactor * variation);
        var limit = Mathf.Max(0f, _halfWidth - Radius);
        var lane = Mathf.Clamp(targetX, -limit, limit);
        Launch(from, new Vector2((lane - from.x) * HorizontalDrag, speed), acceleration);
        _fallGravity = fallGravity;
    }

    public void FrameFlight(float compressionStart, float heightScale, float center, float halfHeight)
    {
        if (State == FishState.Airborne && _gravity < 0f)
        {
            _compressionStart = compressionStart;
            _heightScale = heightScale;
            _lowerEdge = center - halfHeight * 0.5f;
            _lowerMargin = Mathf.Max(0.1f, halfHeight * 0.3f - Radius);
            ShowFlightPosition(Position.x);
        }
    }

    private void ShowFlightPosition(float x)
    {
        // All high fish share one scale, so nearby targets retain their order and spacing.
        // The sprite, aim point, explosion and drone all share one transform.
        var y = _altitude;
        if (y > _compressionStart)
        {
            y = _compressionStart + (y - _compressionStart) * _heightScale;
        }
        // Leave the lowest targets visible during a drone rescue.
        if (y < _lowerEdge)
        {
            y = _lowerEdge - _lowerMargin * (1f - Mathf.Exp((y - _lowerEdge) / _lowerMargin));
        }
        transform.position = new Vector3(x, y, transform.position.z);
    }

    public void BeginTractorPull()
    {
        InTractorBeam = true;
        _velocity = Vector2.zero;
        _gravity = 0f;
    }

    public void SetTractorPullProgress(float progress)
    {
        _tractorScale = Mathf.SmoothStep(1f, 0.14f, progress);
        ApplyAirborneScale();
    }

    /// <summary>Called once by the controller after hook movement and before contact tests.</summary>
    public void Swim(float seconds, Vector2 hookPosition, bool hookActive)
    {
        if (State != FishState.Swimming)
        {
            return;
        }

        var position = transform.position;
        var delta = hookPosition - (Vector2)position;
        _swimming.Advance(seconds, Type.SwimSpeed, hookActive, delta.x, delta.y, out var moveX, out var moveY);
        position.x = FishSchoolLayout.Wrap(position.x + moveX, _wrapSpan);
        // Integrate lunge displacement, but derive oscillation from a fixed spawn origin (never cumulative).
        _originY = Mathf.Clamp(_originY + moveY, _minY, _maxY);
        var previousY = position.y;
        position.y = Mathf.Clamp(_originY + _swimming.WaveOffset, _minY, _maxY);
        // A wrap across the screen isn't a swim through every hook along the way.
        _swimStep = new Vector2(moveX, position.y - previousY);
        transform.position = position;
        ShowSwimPose();
    }

    public void Shock()
    {
        if (IsShocked)
        {
            return;
        }

        IsShocked = true;
        _baseColor = Color.Lerp(_baseColor, new Color(0.35f, 0.75f, 1f), 0.6f);
        _renderer.color = _baseColor;
    }

    /// <summary>Returns true only on the lethal airborne hit; callers award the fish once.</summary>
    public bool TryShoot(int damage = 1)
    {
        if (State != FishState.Airborne || _armor.HitsLeft <= 0 || damage <= 0)
        {
            return false;
        }

        var lethal = _armor.TryHit(damage);
        _damageFlash = 0.065f;
        if (!lethal)
        {
            KnockUp();
        }
        ApplyDamageVisual();
        return lethal;
    }

    private void KnockUp()
    {
        // The drone owns the position of a fish in its beam.
        if (_gravity >= 0f)
        {
            return;
        }

        // Preserve the original pistol lift even under the lighter flight gravity.
        var bounceSquared = -2f * _gravity * 0.625f * _launchHeightFactor;
        var rising = Mathf.Max(0f, _velocity.y);
        // Add height (proportional to speed squared), capping just the bonus. Even an early
        // burst can never slow the initial throw or stack an unlimited amount of extra lift.
        var limitSquared = _naturalRiseSpeed * _naturalRiseSpeed - 2f * _gravity * MaxBounceHeight;
        _velocity.y = Mathf.Sqrt(Mathf.Min(rising * rising + bounceSquared, limitSquared));
    }

    public void PlayShotExit(Vector2 tapPoint)
    {
        State = FishState.Shot;
        _shotFadeElapsed = 0f;
        _shotScale = transform.localScale;
        var recoil = (Position - tapPoint).normalized;
        _velocity = _velocity * 0.18f + recoil * 1.1f + Vector2.up * 1.2f;
        _angularVelocity *= 3f;
    }

    private void CancelSwimming()
    {
        _swimming.Cancel();
        _radiusScale = 1f;
        // Keep the current facing: a hooked fish hangs the way it was swimming.
        ShowBasePose(_flipped);
    }

    /// <summary>The plain swimming look: own scale and color, mirrored when <paramref name="flipped"/>.</summary>
    private void ShowBasePose(bool flipped)
    {
        _shownPhase = FishSwimPhase.Cruise;
        _flipped = flipped;
        _renderer.flipX = _flipped;
        _renderer.color = _baseColor;
        transform.localScale = _baseScale;
    }

    /// <summary>
    /// Updates facing, tint and scale for the current swim phase. Most fish cruise for the whole run,
    /// so this writes to the renderer only when something changed; the warning squash is the one
    /// pose that animates every frame.
    /// </summary>
    private void ShowSwimPose()
    {
        var flipped = _swimming.FacingDirection < 0f;
        if (flipped != _flipped)
        {
            _flipped = flipped;
            _renderer.flipX = flipped;
        }

        var phase = _swimming.Phase;
        var warning = phase == FishSwimPhase.Warning;
        if (warning)
        {
            var pulse = Mathf.Sin(_swimming.WarningProgress * Mathf.PI * 3f);
            transform.localScale = Vector3.Scale(_baseScale, new Vector3(0.82f - pulse * 0.04f, 1.06f + pulse * 0.02f, 1f));
        }

        if (phase == _shownPhase)
        {
            return;
        }

        // Inflation is the only scale change, and it starts and ends with a phase.
        _shownPhase = phase;
        _radiusScale = _swimming.Scale;
        _renderer.color = warning ? Color.Lerp(_baseColor, new Color(1f, 0.45f, 0.2f), 0.65f) : _baseColor;
        if (!warning)
        {
            transform.localScale = _baseScale * _radiusScale;
        }
    }

    private void UpdateHookedPose(float seconds)
    {
        if (State != FishState.Hooked || _hook == null || seconds <= 0f)
        {
            return;
        }

        // Sample after controller movement, including motion of a rotated hook's local tip.
        var anchor = _hook.TransformPoint(_hookOffset);
        var velocityX = (anchor.x - _previousHookPosition.x) / seconds;
        _previousHookPosition = anchor;
        _swayPhase = Mathf.Repeat(_swayPhase + seconds * _swayFrequency * Mathf.PI * 2f, Mathf.PI * 2f);
        var lean = Mathf.Clamp(-velocityX * dragLean, -maxDragLean, maxDragLean);
        var target = _restingAngle + Mathf.Sin(_swayPhase) * swayAngle + lean;
        _hookedAngle = Mathf.SmoothDampAngle(_hookedAngle, target, ref _hookedAngleVelocity,
            Mathf.Max(0.01f, hookedSmoothTime), Mathf.Infinity, seconds);
        transform.rotation = Quaternion.Euler(0f, 0f, _hookedAngle);
        PinMouth(anchor);
    }

    private void PinMouth(Vector3 anchor)
    {
        var sprite = _renderer.sprite;
        // A missing sprite uses a unit rectangle centered on the body pivot.
        var mouth = sprite == null ? _mouthPosition - Vector2.one * 0.5f
            : (Vector2.Scale(_mouthPosition, sprite.rect.size) - sprite.pivot) / sprite.pixelsPerUnit;
        if (_renderer.flipX)
        {
            mouth.x = -mouth.x;
        }
        if (_renderer.flipY)
        {
            mouth.y = -mouth.y;
        }
        transform.position = anchor - transform.TransformVector(mouth);
    }

    private void ApplyDamageVisual()
    {
        var damage = _armor.Damage;
        _renderer.color = _damageFlash > 0f ? new Color(2f, 2f, 2f)
            : Color.Lerp(_baseColor, new Color(1f, 0.28f, 0.15f), damage * 0.85f);
        ApplyAirborneScale();
    }

    private void ApplyAirborneScale()
    {
        var damage = _armor.Damage;
        transform.localScale = Vector3.Scale(_baseScale, new Vector3(1f + damage * 0.16f, 1f - damage * 0.18f, 1f))
            * _tractorScale;
    }

    private void Fly(float seconds)
    {
        if (State != FishState.Airborne || seconds <= 0f)
        {
            return;
        }

        transform.Rotate(0f, 0f, _angularVelocity * seconds, Space.World);
        if (InTractorBeam)
        {
            return; // The tractor beam moves the transform directly.
        }

        var remaining = Mathf.Exp(-HorizontalDrag * seconds);
        var x = Position.x + _velocity.x * (1f - remaining) / HorizontalDrag;
        _velocity.x *= remaining;
        _naturalRiseSpeed = Mathf.Max(0f, _naturalRiseSpeed + _gravity * seconds);

        // Split at both transitions so a long frame covers the same distance as short ones.
        if (_gravity < 0f && _velocity.y + _gravity * seconds <= 0f)
        {
            if (_velocity.y > 0f)
            {
                var rise = -_velocity.y / _gravity;
                _altitude += 0.5f * _velocity.y * rise;
                seconds = Mathf.Max(0f, seconds - rise);
                _velocity.y = 0f;
            }
            _gravity = _fallGravity;
            _velocity.y = Mathf.Max(-MaxFallSpeed, _velocity.y);
            var accelerating = Mathf.Min((-MaxFallSpeed - _velocity.y) / _gravity, seconds);
            _altitude -= MaxFallSpeed * (seconds - accelerating);
            seconds = accelerating;
        }
        _altitude += (_velocity.y + 0.5f * _gravity * seconds) * seconds;
        _velocity.y += _gravity * seconds;
        ShowFlightPosition(x);
    }
}
