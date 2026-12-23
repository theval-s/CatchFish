using UnityEngine;

/// <summary>A bow wave around the hook with a fading wake off each end.</summary>
internal sealed class HookWake
{
    private const int ArcPoints = 11;
    private const float SideDistance = 0.24f;
    private const float StrokeWidth = 0.115f;
    private const float NearSurfaceDepth = 0.28f;
    private static readonly Color Tint = new Color(0.55f, 0.86f, 0.93f, 0.34f);

    private readonly LineRenderer _bow;
    private readonly TrailRenderer _left;
    private readonly TrailRenderer _right;
    private float _heading;
    private bool _hasHeading;
    private float _strength;

    public HookWake(Transform parent, Material material)
    {
        _bow = new GameObject("Hook bow wave").AddComponent<LineRenderer>();
        _bow.transform.SetParent(parent, false);
        _bow.sharedMaterial = material;
        _bow.sortingOrder = 1;
        _bow.useWorldSpace = true;
        _bow.alignment = LineAlignment.TransformZ;
        _bow.widthMultiplier = StrokeWidth;
        _bow.positionCount = ArcPoints;
        _bow.numCornerVertices = 2;
        _left = CreateTrail(parent, material, "Left hook wake");
        _right = CreateTrail(parent, material, "Right hook wake");
        Reset();
    }

    public void Update(Vector3 position, Vector2 velocity, float seconds)
    {
        var depth = -position.y;
        if (depth <= NearSurfaceDepth)
        {
            Reset();
            return;
        }

        var speed = velocity.magnitude;
        var moving = speed > 0.12f;
        var targetStrength = moving ? Mathf.InverseLerp(0.12f, 6f, speed) : 0f;
        _strength = Mathf.MoveTowards(_strength, targetStrength, seconds * 9f);
        if (moving)
        {
            var heading = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            if (_hasHeading && Mathf.Abs(Mathf.DeltaAngle(_heading, heading)) > 115f)
            {
                // A reversal starts new wakes instead of drawing across the hook.
                Reset();
            }

            _heading = _hasHeading ? Mathf.LerpAngle(_heading, heading, 1f - Mathf.Exp(-seconds * 22f)) : heading;
            _hasHeading = true;
        }

        var radians = _heading * Mathf.Deg2Rad;
        var forward = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
        var side = new Vector3(-forward.y, forward.x, 0f);
        var shoulder = position - forward * 0.07f;
        var nose = 0.29f + 0.045f * _strength;
        var color = Tint;
        color.a *= _strength * Mathf.InverseLerp(NearSurfaceDepth, 0.64f, depth);
        _bow.enabled = color.a > 0.005f;
        _bow.startColor = color;
        _bow.endColor = color;
        for (var i = 0; i < ArcPoints; i++)
        {
            var across = 2f * i / (ArcPoints - 1) - 1f;
            // The ends are exactly where the trailing streams begin.
            var bulge = Mathf.Sqrt(Mathf.Max(0f, 1f - across * across));
            _bow.SetPosition(i, shoulder + side * (across * SideDistance) + forward * (bulge * nose));
        }

        UpdateTrail(_left, shoulder - side * SideDistance, color, moving);
        UpdateTrail(_right, shoulder + side * SideDistance, color, moving);
    }

    public void Reset()
    {
        _hasHeading = false;
        _strength = 0f;
        _bow.enabled = false;
        _left.emitting = _right.emitting = false;
        _left.Clear();
        _right.Clear();
    }

    private static TrailRenderer CreateTrail(Transform parent, Material material, string name)
    {
        var trail = new GameObject(name).AddComponent<TrailRenderer>();
        trail.transform.SetParent(parent, false);
        trail.sharedMaterial = material;
        trail.sortingOrder = 1;
        trail.alignment = LineAlignment.TransformZ;
        trail.textureMode = LineTextureMode.Stretch;
        trail.time = 0.27f;
        trail.minVertexDistance = 0.06f;
        trail.startWidth = StrokeWidth;
        trail.endWidth = 0.025f;
        trail.endColor = new Color(Tint.r, Tint.g, Tint.b, 0f);
        return trail;
    }

    private static void UpdateTrail(TrailRenderer trail, Vector3 anchor, Color color, bool moving)
    {
        trail.transform.position = anchor;
        trail.startColor = color;
        trail.emitting = moving && color.a > 0.005f;
    }
}
