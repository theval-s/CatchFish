using UnityEngine;

/// <summary>Draws the water and sends the van's exhaust impacts to its material.</summary>
public class Scenery : MonoBehaviour
{
    private const float Width = 80f;
    private const float SurfaceHeadroom = 0.5f;

    [SerializeField] private Material waterMaterial;
    [SerializeField] private Transform surface;
    [SerializeField] private Material skyMaterial;
    [SerializeField] private Material cloudMaterial;
    [SerializeField] private Sprite[] cloudSprites;

    [Header("Colors")]
    [SerializeField] private Color skyColor = new Color(0.10f, 0.15f, 0.28f);
    [SerializeField] private Color surfaceLight = new Color(0.36f, 0.9f, 0.9f);
    [SerializeField] private Color shallowWater = new Color(0.08f, 0.43f, 0.64f);
    [SerializeField] private Color deepWater = new Color(0.03f, 0.07f, 0.17f);

    [Header("Depth")]
    [SerializeField] private float darkestDepth = 300f;
    [SerializeField] private float maxDepth = 1000f;

    private static readonly int SurfaceLight = Shader.PropertyToID("_SurfaceLight");
    private static readonly int ShallowWater = Shader.PropertyToID("_ShallowWater");
    private static readonly int DeepWater = Shader.PropertyToID("_DeepWater");
    private static readonly int DarkestDepth = Shader.PropertyToID("_DarkestDepth");
    private static readonly int RearJet = Shader.PropertyToID("_RearJet");
    private static readonly int FrontJet = Shader.PropertyToID("_FrontJet");

    private SpriteRenderer _water;
    private MaterialPropertyBlock _properties;
    private FishingSurfaceIntro _van;
    private Camera _camera;
    private SpriteRenderer[] _clouds;
    private float[] _cloudSpeeds;

    private void Awake()
    {
        _camera = Camera.main;
        _camera.backgroundColor = skyColor;
        CreateSky();
        _van = surface != null ? surface.GetComponent<FishingSurfaceIntro>() : null;
        _water = Shapes.CreateBlock("Water", Color.white, new Vector2(Width, maxDepth + SurfaceHeadroom), transform, -10);
        _water.transform.position = Vector3.up * ((SurfaceHeadroom - maxDepth) * 0.5f);
        _water.sharedMaterial = waterMaterial;
        _properties = new MaterialPropertyBlock();
        _properties.SetColor(SurfaceLight, surfaceLight);
        _properties.SetColor(ShallowWater, shallowWater);
        _properties.SetColor(DeepWater, deepWater);
        _properties.SetFloat(DarkestDepth, Mathf.Max(1f, darkestDepth));
        _water.SetPropertyBlock(_properties);
    }

    private void LateUpdate()
    {
        DriftClouds();
        if (_van == null)
        {
            return;
        }

        _van.GetWaterImpacts(out var rear, out var front);
        _properties.SetVector(RearJet, rear);
        _properties.SetVector(FrontJet, front);
        _water.SetPropertyBlock(_properties);
    }

    private void CreateSky()
    {
        var sky = Shapes.CreateBlock("Night sky", Color.white, new Vector2(Width, 50f), transform, -20);
        sky.transform.position = Vector3.up * 24.5f;
        sky.sharedMaterial = skyMaterial;

        if (cloudSprites.Length == 0)
        {
            return;
        }

        const int cloudCount = 8;
        _clouds = new SpriteRenderer[cloudCount];
        _cloudSpeeds = new float[cloudCount];
        var random = new System.Random();
        var firstSprite = random.Next(cloudSprites.Length);
        var halfWidth = _camera.orthographicSize * _camera.aspect;
        for (var i = 0; i < cloudCount; i++)
        {
            var cloud = new GameObject("Night cloud").AddComponent<SpriteRenderer>();
            cloud.transform.SetParent(transform, false);
            cloud.sprite = cloudSprites[(firstSprite + i) % cloudSprites.Length];
            cloud.sharedMaterial = cloudMaterial;
            cloud.sortingOrder = -19;
            cloud.color = new Color(0.68f, 0.72f, 0.9f, 0.71f);
            var side = (i % 2 == 0 ? -1f : 1f) * (0.28f + (float)random.NextDouble() * 0.6f);
            var height = 2.5f + i * 4.6f + (float)random.NextDouble() * 1.6f;
            cloud.transform.position = new Vector3(halfWidth * side, height, 0f);
            cloud.transform.localScale = Vector3.one * (0.72f + (float)random.NextDouble() * 0.44f);
            _clouds[i] = cloud;
            _cloudSpeeds[i] = 0.11f + (float)random.NextDouble() * 0.15f;
        }
    }

    private void DriftClouds()
    {
        if (_clouds == null)
        {
            return;
        }

        var halfWidth = _camera.orthographicSize * _camera.aspect;
        for (var i = 0; i < _clouds.Length; i++)
        {
            var cloud = _clouds[i];
            var wrap = halfWidth + cloud.bounds.extents.x + 0.4f;
            var position = cloud.transform.position;
            position.x = Mathf.Repeat(position.x + wrap + Time.deltaTime * _cloudSpeeds[i], 2f * wrap) - wrap;
            cloud.transform.position = position;
        }
    }
}
