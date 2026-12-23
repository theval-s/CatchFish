using UnityEngine;

/// <summary>A quick burst of pixel sparks at a shot, with a cooler pulse for a miss.</summary>
public class FishingShotEffect : MonoBehaviour
{
    public const float Duration = 0.28f;

    private SpriteRenderer _flash;
    private SpriteRenderer[] _sparks;
    private Color _color;
    private float _reach;
    private float _age;

    public static void Play(Transform parent, Vector2 position, bool hit, bool lethal = false)
    {
        var effect = new GameObject("Shot effect").AddComponent<FishingShotEffect>();
        effect.transform.SetParent(parent, false);
        effect.transform.position = position;
        effect._reach = lethal ? 0.66f : hit ? 0.46f : 0.29f;
        effect._color = hit ? new Color(1f, 0.64f, 0.23f) : new Color(0.58f, 0.82f, 0.98f);

        if (hit)
        {
            effect._flash = Shapes.CreateBlock("Impact flash", new Color(1f, 0.96f, 0.76f),
                Vector2.one * 0.18f, effect.transform, 10);
            effect._flash.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        effect._sparks = new SpriteRenderer[hit ? 8 : 4];
        for (var i = 0; i < effect._sparks.Length; i++)
        {
            var spark = Shapes.CreateBlock("Spark", effect._color, Vector2.one, effect.transform, 10);
            var angle = 360f * i / effect._sparks.Length + 22.5f;
            spark.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            effect._sparks[i] = spark;
        }

        effect.Draw(0f);
        Destroy(effect.gameObject, Duration);
    }

    private void Update()
    {
        _age += Time.deltaTime;
        Draw(Mathf.Clamp01(_age / Duration));
    }

    private void Draw(float progress)
    {
        var travel = 1f - (1f - progress) * (1f - progress);
        var color = _color;
        color.a = (1f - progress) * (1f - progress);
        for (var i = 0; i < _sparks.Length; i++)
        {
            var spark = _sparks[i];
            var radius = Mathf.Lerp(0.10f, _reach * (i % 2 == 0 ? 1f : 0.72f), travel);
            spark.transform.localPosition = spark.transform.localRotation * Vector3.right * radius;
            spark.transform.localScale = new Vector3(Mathf.Lerp(0.14f, 0.035f, progress), 0.052f, 1f);
            spark.color = color;
        }

        if (_flash != null)
        {
            var flash = _flash.color;
            flash.a = 1f - Mathf.Clamp01(progress * 4f);
            _flash.color = flash;
        }
    }
}
