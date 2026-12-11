using UnityEngine;

/// <summary>Stages the surface arrival and casts the gameplay hook into the water.</summary>
public class FishingSurfaceIntro : MonoBehaviour
{
    [SerializeField] private SpriteRenderer fisherman;
    [SerializeField] private Transform rod;
    [SerializeField] private SpriteRenderer rodSprite;
    [SerializeField] private Transform rodTip;
    [SerializeField] private Transform rearTurbine;
    [SerializeField] private Transform frontTurbine;

    private const float ArrivalSeconds = 1.25f;
    private const float ClimbSeconds = 0.55f;
    private const float WindupSeconds = 0.18f;
    private const float SwingSeconds = 0.14f;
    private const float CastSeconds = 0.55f;
    private const float EntryDepth = 0.06f;
    private const float FishingRodAngle = -52f;
    private const float RaisedRodAngle = 24f;

    private Hook _hook;
    private Vector3 _hoverPosition;
    private Vector3 _roofPosition;
    private Vector3 _offscreenPosition;
    private Vector3 _castOrigin;
    private float _landingX;
    private float _elapsed;
    private float _hoverTime;

    public Transform RodTip => rodTip;

    public void Begin(Camera view, Hook hook, float fishingHalfWidth)
    {
        _hook = hook;
        _hoverPosition = transform.localPosition;
        _roofPosition = fisherman.transform.localPosition;
        var viewportWidth = 2f * view.orthographicSize * view.aspect;
        transform.localScale *= Mathf.Min(1f, viewportWidth / 5.5f);
        _landingX = Mathf.Min(2.2f, viewportWidth * 0.44f, fishingHalfWidth);
        _offscreenPosition = _hoverPosition + new Vector3(-viewportWidth * 0.5f - 3f, 1.15f, 0f);
        transform.localPosition = _offscreenPosition;
        fisherman.gameObject.SetActive(false);
        _hook.SetPresentationVisible(false);
    }

    public bool Advance(float deltaTime)
    {
        _elapsed += deltaTime;
        if (_elapsed < ArrivalSeconds)
        {
            var t = _elapsed / ArrivalSeconds;
            var eased = t * t * (3f - 2f * t);
            transform.localPosition = Vector3.Lerp(_offscreenPosition, _hoverPosition, eased);
            // Tilt the jets back to accelerate, then forward to brake.
            SetTurbineAngle(-30f * Mathf.Sin(t * 2f * Mathf.PI));
            return false;
        }

        Hover(deltaTime);
        fisherman.gameObject.SetActive(true);
        var climb = Mathf.Clamp01((_elapsed - ArrivalSeconds) / ClimbSeconds);
        var lift = Mathf.SmoothStep(0f, 1f, climb);
        fisherman.transform.localPosition = _roofPosition + Vector3.down * (1f - lift) * 1.3f;
        if (climb < 1f)
        {
            return false;
        }

        fisherman.sortingOrder = 6;
        rodSprite.sortingOrder = 5;
        var castTime = _elapsed - ArrivalSeconds - ClimbSeconds;
        if (castTime < WindupSeconds)
        {
            SetRodAngle(Mathf.SmoothStep(0f, 38f, castTime / WindupSeconds));
            return false;
        }

        castTime -= WindupSeconds;
        SetRodAngle(Mathf.SmoothStep(38f, FishingRodAngle, Mathf.Clamp01(castTime / SwingSeconds)));
        if (castTime < SwingSeconds)
        {
            return false;
        }

        if (!_hook.gameObject.activeSelf)
        {
            _castOrigin = rodTip.position;
            _hook.transform.position = _castOrigin;
            _hook.SetPresentationVisible(true);
        }

        var cast = Mathf.Clamp01((castTime - SwingSeconds) / CastSeconds);
        var hookPosition = Vector3.Lerp(_castOrigin, new Vector3(_landingX, -EntryDepth, 0f), cast);
        hookPosition.y += Mathf.Sin(cast * Mathf.PI) * 0.85f;
        _hook.transform.position = hookPosition;
        return cast >= 1f;
    }

    public void Hover(float deltaTime)
    {
        _hoverTime += deltaTime;
        var sway = _hoverTime * 2.4f;
        transform.localPosition = _hoverPosition + new Vector3(
            Mathf.Sin(sway) * 0.07f, Mathf.Sin(sway * 1.3f) * 0.07f, 0f);
        SetTurbineAngle(-Mathf.Cos(sway) * 8f);
    }

    public Vector3 GetCatchReleasePoint()
    {
        var scale = transform.lossyScale;
        return new Vector3(rod.position.x + 0.72f * scale.x,
            fisherman.bounds.max.y + 1.1f * scale.y, rod.position.z);
    }

    public void GetWaterImpacts(out Vector2 rear, out Vector2 front)
    {
        rear = ProjectExhaust(rearTurbine);
        front = ProjectExhaust(frontTurbine);
    }

    private static Vector2 ProjectExhaust(Transform turbine)
    {
        var nozzle = turbine.TransformPoint(Vector3.down * 0.26f);
        var exhaust = -turbine.up;
        var distanceToWater = Mathf.Max(0f, nozzle.y / Mathf.Max(0.01f, -exhaust.y));
        var strength = 1f - Mathf.SmoothStep(0f, 1f, (distanceToWater - 0.32f) / 1.05f);
        return new Vector2(nozzle.x + exhaust.x * distanceToWater, strength);
    }

    public void LiftRod(float windup, float lift)
    {
        const float loweredAngle = -68f;
        var preparedAngle = Mathf.Lerp(FishingRodAngle, loweredAngle, windup);
        SetRodAngle(Mathf.Lerp(preparedAngle, RaisedRodAngle, lift));
    }

    public Vector3 SettleRod(float progress)
    {
        SetRodAngle(Mathf.Lerp(RaisedRodAngle, 4f, progress));
        return rodTip.TransformPoint(new Vector3(0.35f, -0.85f, 0f));
    }

    private void SetRodAngle(float angle) => rod.localRotation = Quaternion.Euler(0f, 0f, angle);

    private void SetTurbineAngle(float angle)
    {
        var rotation = Quaternion.Euler(0f, 0f, angle);
        rearTurbine.localRotation = rotation;
        frontTurbine.localRotation = rotation;
    }
}
