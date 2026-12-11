using UnityEngine;

/// <summary>Draws the water and sends the van's exhaust impacts to its material.</summary>
public class Scenery : MonoBehaviour
{
    private const float Width = 80f;
    private const float SurfaceHeadroom = 0.5f;

    [SerializeField] private Material waterMaterial;
    [SerializeField] private Transform surface;

    [Header("Colors")]
    [SerializeField] private Color skyColor = new Color(0.55f, 0.80f, 0.95f);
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

    private void Awake()
    {
        Camera.main.backgroundColor = skyColor;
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
        if (_van == null)
        {
            return;
        }

        _van.GetWaterImpacts(out var rear, out var front);
        _properties.SetVector(RearJet, rear);
        _properties.SetVector(FrontJet, front);
        _water.SetPropertyBlock(_properties);
    }
}
