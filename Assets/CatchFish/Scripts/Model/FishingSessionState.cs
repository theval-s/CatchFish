using System.Collections.Generic;

public enum FishingPhase
{
    Descent,  // hook sinks, dodge fish
    Ascent,   // hook rises, catch fish
    Shooting, // catch flies up, shoot it for money
    Results,  // run summary
    Lifting,  // pull the catch into the air before releasing it
}

/// <summary>
/// One fishing run: the gear it started with and what happened so far. Not saved;
/// only the results are applied to the profile when the run ends.
/// </summary>
public class FishingSessionState
{
    public bool IsFirstRun { get; set; }
    public FishingPhase Phase { get; set; } = FishingPhase.Descent;

    // Gear snapshot taken when the run starts.
    public float MaxDepth { get; set; }
    public EquipmentItem Gun { get; set; }
    public EquipmentItem Rod { get; set; }
    public EquipmentItem Spring { get; set; }
    public HookTools Tools { get; set; }

    public float DepthReached { get; set; }
    public int Caught { get; set; }
    public int Shot { get; set; }
    public int Lost { get; set; }
    public int Earnings { get; set; }
    public bool StolenByDrone { get; set; }

    /// <summary>The shark that took the hook, or null.</summary>
    public string BittenBy { get; set; }

    /// <summary>Fish shot during the run: fish id → count. Sent to the backend, which pays for them.</summary>
    public Dictionary<string, int> ShotFish { get; } = new Dictionary<string, int>();

    /// <summary>Shot fish that an eel had shocked: fish id → count.</summary>
    public Dictionary<string, int> ShockedFish { get; } = new Dictionary<string, int>();

    /// <summary>Direct hits, piercing and blasts all use the same rewards and jellyfish penalties.</summary>
    public int RecordKill(FishType type, bool shocked)
    {
        var value = shocked ? type.Value / 2 : type.Value;
        Shot++;
        Earnings += value;
        Add(ShotFish, type.Id);
        if (shocked)
        {
            Add(ShockedFish, type.Id);
        }
        return value;
    }

    private static void Add(Dictionary<string, int> counts, string id)
    {
        counts.TryGetValue(id, out var count);
        counts[id] = count + 1;
    }
}
