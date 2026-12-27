using System.Collections.Generic;
using UnityEngine;
using VContainer;

/// <summary>
/// Fills the water with fish before each run. Deeper water has more fish, pricier species
/// and harder patterns (rows with one gap, vertical walls).
/// </summary>
public class FishSpawner : MonoBehaviour
{
    [SerializeField] private Fish fishPrefab;
    [SerializeField] private FishSkinCatalog skins;
    [SerializeField] private FishBehaviorCatalog behaviors;
    [SerializeField] private float halfWidth = 3f;

    [Header("Density")]
    [SerializeField] private float firstSpawnDepth = 4f;
    [SerializeField] private float shallowDensity = 1.34f;
    [SerializeField] private float bandHeight = 4f;
    [SerializeField] private float groupsPerBand = 0.8f;
    [SerializeField] private float extraGroupsPer100m = 1.2f;

    [Header("Patterns")]
    [SerializeField] private float patternStartDepth = 18f;
    [Range(0f, 1f)] [SerializeField] private float patternChance = 0.25f;

    private readonly List<Fish> _fish = new List<Fish>();
    private readonly List<FishType> _candidates = new List<FishType>();
    private ConfigService _config;
    private bool _withSharks = true;
    private DepthPreset _preset;
    private int _band;
    private float _direction;

    public float HalfWidth => halfWidth;
    public IReadOnlyList<Fish> AllFish => _fish;

    [Inject]
    public void Construct(ConfigService config)
    {
        _config = config;
    }

    /// <summary>Fills the water down to the line's reach. The first run gets no sharks.</summary>
    public void SpawnOcean(float maxDepth, bool withSharks = true)
    {
        Clear();
        _withSharks = withSharks;

        // Fill the view below the hook, but avoid squeezing a whole extra band against the seabed.
        var seabed = 0f;
        foreach (var species in _config.Config.Fish)
        {
            seabed = Mathf.Max(seabed, species.MaxDepth);
        }
        var lastDepth = Mathf.Min(maxDepth + bandHeight * 2f, seabed - bandHeight);
        var previousRegion = -1;
        _band = 0;
        _direction = RandomDirection();
        for (var depth = firstSpawnDepth; depth <= lastDepth; depth += bandHeight)
        {
            var region = DepthPreset.Region(depth);
            if (previousRegion != region)
            {
                previousRegion = region;
                _preset = new DepthPreset(region, (DepthPreset.Style)Random.Range(0, 5));
            }

            CollectCandidates(depth);
            if (_candidates.Count == 0)
            {
                continue;
            }

            var groups = RollGroupCount(depth);
            _band++;
            for (var i = 0; i < groups; i++)
            {
                _direction = _preset.AlternateDirections ? -_direction : RandomDirection();
                var data = PickWeighted();
                var groupDepth = depth + Random.Range(0f, bandHeight);
                SpawnGroup(data, groupDepth);
            }
        }
    }

    public void Remove(Fish fish, float delay = 0f)
    {
        _fish.Remove(fish);
        Destroy(fish.gameObject, delay);
    }

    public void Swim(float seconds, Vector2 hookPosition, bool hookActive)
    {
        foreach (var fish in _fish)
        {
            fish.Swim(seconds, hookPosition, hookActive);
        }
    }

    public void Clear()
    {
        foreach (var fish in _fish)
        {
            if (fish != null)
            {
                Destroy(fish.gameObject);
            }
        }

        _fish.Clear();
    }

    private void SpawnGroup(FishType data, float depth)
    {
        var behavior = behaviors == null ? null : behaviors.Get(data.Id);
        if (behavior != null && behavior.School)
        {
            SpawnSchool(data, depth, behavior);
        }
        else if (depth < patternStartDepth || data.IsCollectible || data.Value <= 0 || !string.IsNullOrEmpty(data.Kind)
            || Random.value > patternChance * _preset.PatternScale * (depth < 50f ? 0.6f : 1f))
        {
            SpawnSingle(data, depth);
        }
        else if (Random.value < _preset.RowChance)
        {
            SpawnRow(data, depth);
        }
        else
        {
            SpawnColumn(data, depth);
        }
    }

    private void SpawnSchool(FishType data, float depth, FishBehaviorSettings behavior)
    {
        var skin = skins.Get(data.Id);
        var width = skin.sprite == null ? data.Size * 1.5f : skin.sprite.bounds.size.x * data.Size;
        var span = halfWidth + Mathf.Max(data.Size * 0.5f, width * 0.5f) * 1.08f;
        var spacing = width + behavior.SchoolSpacing;
        var count = FishSchoolLayout.FitCount(Random.Range(behavior.SchoolMin, behavior.SchoolMax + 1),
            span, spacing, behavior.SchoolGap);
        var start = Random.Range(-span, span);
        var direction = _direction;
        for (var i = 0; i < count; i++)
        {
            var x = FishSchoolLayout.Wrap(start + i * spacing, span);
            var offset = i % 2 == 0 ? 0f : behavior.SchoolVerticalOffset;
            CreateFish(data, new Vector2(x, -depth + offset), direction);
        }
    }

    private void SpawnSingle(FishType data, float depth)
    {
        var x = Random.Range(-halfWidth + data.Size, halfWidth - data.Size);
        CreateFish(data, new Vector2(x, -depth), _direction);
    }

    /// <summary>A row across the screen with a gap the hook has to slip through.</summary>
    private void SpawnRow(FishType data, float depth)
    {
        var gapSlots = depth < 50f ? 3 : 2;
        var span = halfWidth + data.Size * 0.5f;
        var spacing = data.Size * 1.5f + 0.3f;
        var slots = Mathf.FloorToInt(2f * span / spacing);
        var direction = _direction;
        var startX = Random.Range(-span, span);

        for (var slot = 0; slot < Mathf.Max(1, slots - gapSlots); slot++)
        {
            var x = startX + slot * spacing;
            if (x > span)
            {
                x -= 2f * span;
            }

            CreateFish(data, new Vector2(x, -depth), direction);
        }
    }

    /// <summary>A vertical stack of fish: a moving wall.</summary>
    private void SpawnColumn(FishType data, float depth)
    {
        var count = depth < 50f ? Random.Range(2, 4) : Random.Range(3, 7);
        var x = Random.Range(-halfWidth + data.Size, halfWidth - data.Size);
        var direction = _direction;
        for (var i = 0; i < count; i++)
        {
            CreateFish(data, new Vector2(x, -(depth + i * (data.Size + 0.15f))), direction);
        }
    }

    private Fish CreateFish(FishType data, Vector2 position, float direction)
    {
        var fish = Instantiate(fishPrefab, position, Quaternion.identity, transform);
        fish.name = data.Name;
        fish.Init(data, skins.Get(data.Id), direction, halfWidth, behaviors == null ? null : behaviors.Get(data.Id));
        _fish.Add(fish);
        return fish;
    }

    private void CollectCandidates(float depth)
    {
        _candidates.Clear();
        foreach (var data in _config.Config.Fish)
        {
            if (data.LivesAt(depth) && depth < data.MaxDepth && data.SpawnWeight > 0f
                && (_withSharks || !data.IsKind(FishKinds.Shark)))
            {
                _candidates.Add(data);
            }
        }
    }

    private int RollGroupCount(float depth)
    {
        var expected = groupsPerBand + extraGroupsPer100m * depth / 100f;
        expected *= _preset.Density(_band) * (depth < 50f ? shallowDensity : 1f);
        var whole = Mathf.FloorToInt(expected);
        return whole + (Random.value < expected - whole ? 1 : 0);
    }

    private FishType PickWeighted()
    {
        var total = 0f;
        foreach (var data in _candidates)
        {
            total += _preset.Weight(data);
        }

        var roll = Random.Range(0f, total);
        foreach (var data in _candidates)
        {
            roll -= _preset.Weight(data);
            if (roll <= 0f)
            {
                return data;
            }
        }

        return _candidates[_candidates.Count - 1];
    }

    private static float RandomDirection() => Random.value < 0.5f ? -1f : 1f;
}
