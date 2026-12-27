using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Stable save keys, also the display order of the shelves.</summary>
public static class EquipmentSlots
{
    public const string Gun = "Guns";
    public const string Rod = "Rods";
    public const string Line = "Lines";
    public const string Spring = "Springs";
    public const string Drill = "Drills";
    public const string Fan = "Fans";
    public static readonly string[] All = { Gun, Rod, Line, Spring, Drill, Fan };
}

/// <summary>One permanent item. Its id also identifies its illustration.</summary>
public sealed class EquipmentItem
{
    public string Id { get; }
    public string Slot { get; }
    public string Title { get; }
    public string Description { get; }
    public int Price { get; }
    // Steering/height multiplier, metres of line, drill seconds or fan charges, depending on the slot.
    public float Value { get; }
    public int Damage { get; }
    public int ShotsPerSecond { get; }
    public bool Automatic { get; }
    public float MaxSpread { get; }
    /// <summary>Additional targets a bullet can hit beyond the aimed fish.</summary>
    public int Pierce { get; }

    internal EquipmentItem(string slot, string id, string title, string description, int price, float value = 1f,
        int damage = 0, int rate = 0, float spread = 0f, bool automatic = false, int pierce = 0)
    {
        Slot = slot;
        Id = id;
        Title = title;
        Description = description;
        Price = price;
        Value = value;
        Damage = damage;
        ShotsPerSecond = rate;
        MaxSpread = spread;
        Automatic = automatic;
        Pierce = pierce;
    }
}

/// <summary>First item on each shelf is the free starter. No purchase prerequisites.</summary>
public static class EquipmentCatalog
{
    public static readonly IReadOnlyList<EquipmentItem> Items = Array.AsReadOnly(new[]
    {
        new EquipmentItem(EquipmentSlots.Gun, "pm", "PM Makarov", "One tap, one shot. Pick a carp out of a crowd.",
            0, damage: 2),
        new EquipmentItem(EquipmentSlots.Gun, "kedr", "PP-91 Kedr", "Hold to fire. Line up two fish per bullet.",
            150, damage: 1, rate: 12, spread: 0.72f, automatic: true, pierce: 1),
        new EquipmentItem(EquipmentSlots.Gun, "akm", "AKM", "Short bursts can punch through three fish at once.",
            2500, damage: 3, rate: 9, spread: 1.38f, automatic: true, pierce: 2),

        new EquipmentItem(EquipmentSlots.Rod, "bamboo", "Grandpa's Bamboo Rod", "Still has his initials scratched into the grip.", 0),
        new EquipmentItem(EquipmentSlots.Rod, "fiberglass", "Soviet Fiberglass Rod", "Made in 1986. Still under warranty.", 18, 1.2f),
        new EquipmentItem(EquipmentSlots.Rod, "telescopic", "Telescopic Rod", "Slips through gaps and fits in a glove box.", 120, 1.45f),
        new EquipmentItem(EquipmentSlots.Rod, "carbon", "Carbon Spinning Rod", "Light enough to steer with two fingers.", 800, 1.75f),
        new EquipmentItem(EquipmentSlots.Rod, "deep-sea", "Reinforced Deep-Sea Rod", "Built for the sea. Tested in a canal.", 3500, 2.1f),

        new EquipmentItem(EquipmentSlots.Line, "nylon", "Old Nylon Line", "Just enough to reach the first Mirror Carp.", 0, 50),
        new EquipmentItem(EquipmentSlots.Line, "mono", "Monofilament Line", "Long enough to meet a Needlefish.", 30, 80),
        new EquipmentItem(EquipmentSlots.Line, "reinforced", "Reinforced Line", "Watch for jaws on the way back up.", 120, 120),
        new EquipmentItem(EquipmentSlots.Line, "braid", "Braided Line", "The Crownfin swims down here.", 400, 170),
        new EquipmentItem(EquipmentSlots.Line, "industrial", "Industrial Fishing Line", "The trawler captain gave us the offcuts.", 1200, 230),
        new EquipmentItem(EquipmentSlots.Line, "steel", "Steel Fishing Cable", "Careful. It remembers every kink.", 3000, 300),
        new EquipmentItem(EquipmentSlots.Line, "winch", "Winch Cable", "If it snags, we'll just move the van.", 7500, 400),

        new EquipmentItem(EquipmentSlots.Spring, "standard", "No Spring", "Just Petrovich and a good flick of the wrist.", 0),
        new EquipmentItem(EquipmentSlots.Spring, "mattress", "Mattress Spring", "One less squeak back at the apartment.", 48, 1.3f),
        new EquipmentItem(EquipmentSlots.Spring, "uaz", "UAZ Suspension Spring", "The van hovers now. This was going spare.", 1200, 1.7f),

        new EquipmentItem(EquipmentSlots.Drill, "bare-hook", "No Drill", "A hook, a steady hand and a gap in the school.", 0, 0),
        new EquipmentItem(EquipmentSlots.Drill, "drill", "Household Drill", "Cut through fish on the way down. Even sharks.", 350, 2),
        new EquipmentItem(EquipmentSlots.Drill, "auger", "Industrial Auger", "Same speed, bigger tank. Refills every run.", 2500, 5),

        new EquipmentItem(EquipmentSlots.Fan, "bare-line", "No Fan", "The first fish turns the hook around.", 0, 0),
        new EquipmentItem(EquipmentSlots.Fan, "second-wind", "Second Wind", "Zaps the first fish on the way down. Sharks are immune.", 250, 1)
    });

    public static EquipmentItem Find(string id) => Items.FirstOrDefault(item => item.Id == id);
    public static EquipmentItem Starter(string slot) => Items.First(item => item.Slot == slot);
}

/// <summary>Owned items and the one selected item in each slot persist independently.</summary>
public sealed class EquipmentState
{
    public List<string> Owned { get; set; } = EquipmentSlots.All.Select(slot => EquipmentCatalog.Starter(slot).Id).ToList();
    public Dictionary<string, string> Equipped { get; set; } =
        EquipmentSlots.All.ToDictionary(slot => slot, slot => EquipmentCatalog.Starter(slot).Id);

    // Saves made before drills and fans also own their free, empty slots.
    public bool Owns(string id) => Owned.Contains(id) || EquipmentCatalog.Find(id)?.Price == 0;

    public EquipmentItem Get(string slot)
    {
        var item = Equipped.TryGetValue(slot, out var id) ? EquipmentCatalog.Find(id) : null;
        return item != null && item.Slot == slot && Owns(id) ? item : EquipmentCatalog.Starter(slot);
    }

    public bool TryEquip(string id, PlayerState player)
    {
        var item = EquipmentCatalog.Find(id);
        if (item == null)
        {
            return false;
        }

        if (!Owns(id))
        {
            if (player.DirtyRubles < item.Price)
            {
                return false;
            }

            player.DirtyRubles -= item.Price;
            Owned.Add(id);
        }

        Equipped[item.Slot] = id;
        return true;
    }
}
