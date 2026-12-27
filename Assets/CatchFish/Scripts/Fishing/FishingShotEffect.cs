using UnityEngine;

/// <summary>A quick burst of pixel sparks at a shot, with a cooler pulse for a miss.</summary>
public class FishingShotEffect : MonoBehaviour
{
    public const float Duration = 0.28f;

    private SpriteRenderer _flash;
    private readonly SpriteRenderer[] _sparks = new SpriteRenderer[10];
    private int _count;
    private bool _hit;
    private Color _color;
    private float _reach;
    private float _age;

    public static FishingShotEffect Create(Transform parent)
    {
        var effect = new GameObject("Shot effect").AddComponent<FishingShotEffect>();
        effect.transform.SetParent(parent, false);
        effect._flash = Shapes.CreateBlock("Impact flash", new Color(1f, 0.96f, 0.76f),
            Vector2.one * 0.18f, effect.transform, 10);
        effect._flash.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        for (var i = 0; i < effect._sparks.Length; i++)
        {
            effect._sparks[i] = Shapes.CreateBlock("Spark", Color.white, Vector2.one, effect.transform, 10);
        }
        return effect;
    }

    public void Play(Vector2 position, bool hit, bool lethal, bool armored, float explosionRadius)
    {
        gameObject.SetActive(true);
        transform.position = position;
        _age = 0f;
        _reach = lethal ? 0.66f : hit ? 0.46f : 0.29f;
        _color = !hit ? new Color(0.68f, 0.9f, 1f) :
            armored ? new Color(1f, 0.8f, 0.28f) : new Color(1f, 0.14f, 0.24f);
        if (explosionRadius > 0f)
        {
            _reach = explosionRadius;
            _color = new Color(1f, 0.55f, 0.12f);
        }
        _hit = hit;
        _flash.enabled = hit;
        _count = lethal ? 10 : hit ? 7 : 6;
        for (var i = 0; i < _sparks.Length; i++)
        {
            _sparks[i].enabled = i < _count;
            var angle = !hit && position.y <= 0f ? 15f + 30f * i : 360f * i / _count + 22.5f;
            _sparks[i].transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
        Draw(0f);
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (_age >= Duration)
        {
            gameObject.SetActive(false);
            return;
        }
        Draw(_age / Duration);
    }

    private void Draw(float progress)
    {
        var travel = 1f - (1f - progress) * (1f - progress);
        var color = _color;
        color.a = (1f - progress) * (1f - progress);
        for (var i = 0; i < _count; i++)
        {
            var spark = _sparks[i];
            var radius = Mathf.Lerp(0.10f, _reach * (i % 2 == 0 ? 1f : 0.72f), travel);
            spark.transform.localPosition = spark.transform.localRotation * Vector3.right * radius
                + Vector3.down * (progress * progress * (_hit ? 0.46f : 0.04f));
            spark.transform.localScale = new Vector3(Mathf.Lerp(0.14f, 0.035f, progress), 0.052f, 1f);
            spark.color = color;
        }

        if (_hit)
        {
            var flash = _flash.color;
            flash.a = 1f - Mathf.Clamp01(progress * 4f);
            _flash.color = flash;
        }
    }
}
