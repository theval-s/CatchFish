/// <summary>One roll per depth region; adjusts formations without changing depth eligibility.</summary>
public readonly struct DepthPreset
{
    public enum Style { Mixed, Migration, Heavy, Crossings, Pockets }

    private readonly Style _style;
    private readonly int _region;

    public DepthPreset(int region, Style style)
    {
        _region = region;
        _style = style;
    }

    public static int Region(float depth) => depth < 50f ? 0 : depth < 100f ? 1 :
        depth < 180f ? 2 : depth < 280f ? 3 : 4;

    public float Density(int band)
    {
        // Schools and formations create several fish for a single group.
        switch (_style)
        {
            case Style.Migration: return 0.88f;
            case Style.Heavy: return 0.97f;
            case Style.Crossings: return 1.07f;
            case Style.Pockets: return band % 3 == 1 ? 0.45f : 1.25f;
            default: return 1f;
        }
    }

    public float PatternScale => _style == Style.Crossings ? 1.2f : _style == Style.Pockets ? 1.1f : 0.85f;
    public float RowChance => _style == Style.Migration ? 0.85f : _style == Style.Heavy ? 0.25f : 0.5f;
    public bool AlternateDirections => _style == Style.Crossings;

    public float Weight(FishType fish)
    {
        // Only bias ordinary fish. Hazards and rare quest fish stay in every eligible pool.
        if (fish.IsCollectible || fish.Value <= 0 || !string.IsNullOrEmpty(fish.Kind))
        {
            return fish.SpawnWeight;
        }

        var favored = _style == Style.Migration ? (_region < 3 ? "f3" : "f8")
            : _style == Style.Heavy ? (_region < 2 ? "f2" : _region == 2 ? "f10" : "f11")
            : _style == Style.Crossings ? (_region == 0 ? "f1" : _region < 3 ? "f4" : "f12")
            : null;
        return fish.SpawnWeight * (favored == fish.Id ? 1.65f : 1f);
    }
}
