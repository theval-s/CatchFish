using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The hook at the end of the line. GameManager tells it where to go;
/// the hook handles movement, collisions with fish and holding the catch.
/// </summary>
public class Hook : MonoBehaviour
{
    [SerializeField] private float sideSpeed = 14f;
    [SerializeField] private float hitRadius = 0.3f;
    [SerializeField] private float catchRadius = 0.55f;

    [Header("Catch attachment")]
    [Tooltip("Hook-local point where caught fish hold on by their mouths; match the tip of HookVisual.")]
    [SerializeField] private Vector2 catchPoint = new Vector2(0f, -0.18f);

    [Header("Line")]
    [Tooltip("The rod tip the line hangs from, in world space: match it to the rod in Surface.prefab.")]
    [SerializeField] private Vector2 lineStart = new Vector2(0.6f, 0.9f);
    [SerializeField] private Vector2 lineEye = new Vector2(-0.09375f, 0.25f);
    [SerializeField] private Material lineMaterial;
    [SerializeField] private Color lineColor = new Color(0.92f, 0.98f, 1f, 0.8f);
    [SerializeField] private float lineWidth = 0.032f;

    private readonly List<Fish> _caught = new List<Fish>();
    private LineRenderer _line;
    private HookWake _wake;
    private Vector3 _previousPosition;
    private float _lean;
    private float _leanVelocity;
    private float _targetX;
    private bool _swaying;
    private float _swayTime;
    private Vector3 _verticalHangingOffset;
    private float _initialLineAngle;
    private Quaternion _initialHookTilt;

    public IReadOnlyList<Fish> Caught => _caught;
    public int Capacity { get; private set; }
    public int HitsLeft { get; private set; }
    public bool IsFull => _caught.Count >= Capacity;
    public float Depth => -transform.position.y;
    public Transform LineAnchor { get; set; }
    private Vector3 LineStartWorld => LineAnchor != null ? LineAnchor.position : (Vector3)lineStart;

    // The hook's look is the HookVisual.prefab child in the scene; only the line is drawn here.
    private void Awake()
    {
        var lineObject = new GameObject("Fishing Line");
        lineObject.transform.SetParent(transform, false);
        _line = lineObject.AddComponent<LineRenderer>();
        _line.sharedMaterial = lineMaterial;
        _line.sortingOrder = 2;
        _line.useWorldSpace = true;
        _line.alignment = LineAlignment.TransformZ;
        _line.textureMode = LineTextureMode.Stretch;
        _line.positionCount = 2;
        _line.startColor = lineColor;
        _line.endColor = lineColor;
        // Leave room on either side for the line shader's subpixel coverage.
        _line.widthMultiplier = lineWidth * 3f;

        _wake = new HookWake(transform, lineMaterial);
    }

    private void OnEnable()
    {
        _previousPosition = transform.position;
        _wake.Reset();
    }

    private void LateUpdate()
    {
        if (!_swaying)
        {
            var position = transform.position;
            var delta = position - _previousPosition;
            var underwater = Depth > 0.24f;
            var frameTime = Mathf.Max(Time.deltaTime, 0.001f);
            var lean = underwater ? Mathf.Clamp(-delta.x / frameTime * 1.8f, -21f, 21f) : 0f;
            _lean = Mathf.SmoothDampAngle(_lean, lean, ref _leanVelocity, 0.085f);
            transform.localRotation = Quaternion.Euler(0f, 0f, _lean);
            _wake.Update(position, delta / frameTime, Time.deltaTime);
            _previousPosition = position;
        }

        _line.SetPosition(0, LineStartWorld);
        _line.SetPosition(1, transform.TransformPoint(lineEye));
    }

    public void SetPresentationVisible(bool visible) => gameObject.SetActive(visible);

    public void SwayForResults(float seconds)
    {
        var anchor = LineStartWorld;
        if (!_swaying)
        {
            _swaying = true;
            _swayTime = 0f;
            var offset = transform.TransformPoint(lineEye) - anchor;
            _verticalHangingOffset = new Vector3(0f, -((Vector2)offset).magnitude, offset.z);
            _initialLineAngle = Vector2.SignedAngle(Vector2.down, offset);
            _initialHookTilt = Quaternion.Inverse(Quaternion.Euler(0f, 0f, _initialLineAngle)) * transform.rotation;
            _wake.Reset();
            return;
        }

        _swayTime += seconds;
        // Start at the current angle, then swing through the point directly below the rod.
        var damping = _swayTime * 2.4f;
        var release = 1f - (1f + damping) * Mathf.Exp(-damping);
        var idleAmplitude = Mathf.Min(7f, Mathf.Atan2(0.10f, -_verticalHangingOffset.y) * Mathf.Rad2Deg);
        var amplitude = Mathf.Lerp(_initialLineAngle, idleAmplitude * Mathf.Sign(_initialLineAngle), release);
        var swing = Quaternion.Euler(0f, 0f, Mathf.Cos(_swayTime * 3.2f) * amplitude);
        transform.rotation = swing * Quaternion.Slerp(_initialHookTilt, Quaternion.identity, release);
        transform.position = anchor + swing * _verticalHangingOffset - transform.TransformVector(lineEye);
    }

    public void ResetForRun(int hits, int capacity)
    {
        _caught.Clear();
        HitsLeft = hits;
        Capacity = capacity;
        _targetX = 0f;
        _swaying = false;
        transform.position = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        _previousPosition = transform.position;
        _lean = _leanVelocity = 0f;
        _wake.Reset();
    }

    public void SetTargetX(float x, float halfWidth) => _targetX = Mathf.Clamp(x, -halfWidth, halfWidth);

    public void Move(float verticalSpeed)
    {
        var position = transform.position;
        position.x = Mathf.MoveTowards(position.x, _targetX, sideSpeed * Time.deltaTime);
        position.y += verticalSpeed * Time.deltaTime;
        transform.position = position;
    }

    public void SetDepth(float depth)
    {
        var position = transform.position;
        position.y = -depth;
        transform.position = position;
    }

    public bool IsHitBy(Fish fish) => IsTouching(fish, hitRadius);

    public bool CanCatch(Fish fish) => IsTouching(fish, catchRadius);

    /// <summary>Uses up one hit. Returns false if the line can't take any more.</summary>
    public bool AbsorbHit()
    {
        HitsLeft--;
        return HitsLeft >= 0;
    }

    public bool TryCatch(Fish fish)
    {
        if (IsFull || fish.State != FishState.Swimming)
        {
            return false;
        }

        _caught.Add(fish);
        fish.AttachToHook(transform, catchPoint);
        return true;
    }

    private bool IsTouching(Fish fish, float radius)
    {
        var reach = radius + fish.Radius;
        return ((Vector2)transform.position - fish.Position).sqrMagnitude <= reach * reach;
    }
}
