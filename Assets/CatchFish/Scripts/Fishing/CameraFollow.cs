using UnityEngine;

/// <summary>Smoothly moves the camera vertically to <see cref="TargetY"/>.</summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private float smoothTime = 0.15f;

    private float _velocity;
    private Vector3 _shakeOffset;
    private Camera _camera;
    private float _baseSize;
    private float _shakeLeft;
    private float _shakeStrength;

    private const float ShakeSeconds = 0.19f;

    public float TargetY { get; set; }
    public float SmoothTime => smoothTime;
    public float MinimumHalfWidth { get; set; }

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        _baseSize = _camera.orthographicSize;
    }

    public void Shake(float strength)
    {
        _shakeStrength = Mathf.Max(strength, _shakeStrength * _shakeLeft / ShakeSeconds);
        _shakeLeft = ShakeSeconds;
    }

    private void LateUpdate()
    {
        // Only the screen aspect can change the scale. The catch never changes target size.
        _camera.orthographicSize = Mathf.Max(_baseSize, MinimumHalfWidth / _camera.aspect);
        var position = transform.position - _shakeOffset;
        position.y = Mathf.SmoothDamp(position.y, TargetY, ref _velocity, smoothTime);
        _shakeLeft = Mathf.Max(0f, _shakeLeft - Time.deltaTime);
        var remaining = _shakeLeft / ShakeSeconds;
        var wave = (1f - remaining) * Mathf.PI * 4f;
        _shakeOffset = new Vector3(Mathf.Cos(wave), Mathf.Sin(wave * 1.3f) * 0.65f, 0f)
            * (_shakeStrength * remaining * remaining);
        transform.position = position + _shakeOffset;
    }

    private void OnDisable()
    {
        transform.position -= _shakeOffset;
        _shakeOffset = Vector3.zero;
        _shakeLeft = 0f;
    }
}
