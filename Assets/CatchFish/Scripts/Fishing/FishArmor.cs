using System;

/// <summary>Tracks airborne damage and reports a lethal hit exactly once per initialization.</summary>
public sealed class FishArmor
{
    public int HitsLeft { get; private set; }
    public int TotalHits { get; private set; }
    public float Damage => 1f - (float)HitsLeft / TotalHits;

    public void Reset(int hits)
    {
        TotalHits = Math.Max(1, hits);
        HitsLeft = TotalHits;
    }

    public bool TryHit(int damage = 1)
    {
        if (HitsLeft <= 0 || damage <= 0)
        {
            return false;
        }

        HitsLeft = Math.Max(0, HitsLeft - damage);
        return HitsLeft == 0;
    }
}
