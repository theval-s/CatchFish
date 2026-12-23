using System;
using System.Collections.Generic;

/// <summary>
/// The player's profile. The backend owns it: the client gets the whole profile back after every
/// action and never sends it. Split into parts that belong to different services.
/// </summary>
public class GameState
{
    public PlayerState Player { get; set; } = new PlayerState();
    public QuestProgressState Quests { get; set; } = new QuestProgressState();
    public UpgradeProgressState Upgrades { get; set; } = new UpgradeProgressState();
    public DailyRewardState Daily { get; set; } = new DailyRewardState();
    public EnergyState Energy { get; set; } = new EnergyState();
    public SchoolState School { get; set; } = new SchoolState();

    /// <summary>Home object id → its level; untouched objects aren't here.</summary>
    public Dictionary<string, HomeObjectState> Home { get; set; } = new Dictionary<string, HomeObjectState>();

    /// <summary>Experiment id → the variant this player is in.</summary>
    public Dictionary<string, string> Experiments { get; set; } = new Dictionary<string, string>();

    /// <summary>The fishing run the backend expects results for, or null.</summary>
    public ActiveRunState ActiveRun { get; set; }

    /// <summary>Server time of the last change.</summary>
    public DateTime SavedAt { get; set; }
}

/// <summary>The nickname, currencies, the fish collection and how many fishing runs were finished.</summary>
public class PlayerState
{
    /// <summary>Shown to the player; the server gives every profile one ("Fisher1234") until they change it.</summary>
    public string Nickname { get; set; } = "";

    public int RunsCompleted { get; set; }
    public int Gems { get; set; }
    public int LaunderedRubles { get; set; }
    public int DirtyRubles { get; set; }
    public int Reputation { get; set; }

    /// <summary>Fish id → how many collectible fish of that kind the player has.</summary>
    public Dictionary<string, int> FishCollection { get; set; } = new Dictionary<string, int>();

    /// <summary>A currency or collectible fish by resource id (see <see cref="ResourceIds"/>).</summary>
    public int GetResource(string id)
    {
        switch (id)
        {
            case ResourceIds.DirtyRubles: return DirtyRubles;
            case ResourceIds.LaunderedRubles: return LaunderedRubles;
            case ResourceIds.Reputation: return Reputation;
            case ResourceIds.Gems: return Gems;
        }

        if (ResourceIds.IsFish(id))
        {
            return FishCollection.TryGetValue(id, out var count) ? count : 0;
        }

        throw new ArgumentException($"Unknown resource id '{id}'");
    }

    public void SetResource(string id, int value)
    {
        switch (id)
        {
            case ResourceIds.DirtyRubles:
                DirtyRubles = value;
                return;
            case ResourceIds.LaunderedRubles:
                LaunderedRubles = value;
                return;
            case ResourceIds.Reputation:
                Reputation = value;
                return;
            case ResourceIds.Gems:
                Gems = value;
                return;
        }

        if (ResourceIds.IsFish(id))
        {
            FishCollection[id] = value;
            return;
        }

        throw new ArgumentException($"Unknown resource id '{id}'");
    }
}

/// <summary>Which quests are open and which are done.</summary>
public class QuestProgressState
{
    public List<int> Active { get; set; } = new List<int>();
    public List<int> Completed { get; set; } = new List<int>();
}

/// <summary>Levels of everything the player has upgraded.</summary>
public class UpgradeProgressState
{
    /// <summary>Gear id → level.</summary>
    public Dictionary<string, int> GearLevels { get; set; } = new Dictionary<string, int>();
}

/// <summary>A fishing run the backend has started, with what it needs to check the results.</summary>
public class ActiveRunState
{
    public string Id { get; set; }
    public DateTime StartedAt { get; set; }

    // Gear at the start of the run: the results can't go deeper or hold more fish than this.
    public float MaxDepth { get; set; }
    public int Capacity { get; set; }
}

/// <summary>Where the player is in the daily reward track.</summary>
public class DailyRewardState
{
    /// <summary>Index of the reward the next claim gives.</summary>
    public int NextDay { get; set; }

    /// <summary>Server calendar day of the last claim (days since 1970); -1 = never.</summary>
    public int LastClaimDay { get; set; } = -1;
}

/// <summary>Energy as of <see cref="UpdatedAt"/>; <see cref="EnergyService"/> adds what came back since.</summary>
public class EnergyState
{
    public int Amount { get; set; }

    /// <summary>When the next point started to regenerate (server time).</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>The player's school classes; the server pays them out on every request.</summary>
public class SchoolState
{
    /// <summary>Class id → state; untouched classes aren't here.</summary>
    public Dictionary<string, SchoolClassState> Classes { get; set; } = new Dictionary<string, SchoolClassState>();

    public DateTime LastTransactionAt { get; set; }
}

public class SchoolClassState
{
    public bool HasTutor { get; set; }
    public int Students { get; set; }
}

/// <summary>A home object's level and the steps done towards the next one.</summary>
public class HomeObjectState
{
    public int Level { get; set; }
    public int Steps { get; set; }
}
