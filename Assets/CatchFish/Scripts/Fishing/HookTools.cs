using System;

/// <summary>Fuel and protection last for this descent only. Nothing here is written to the profile.</summary>
public sealed class HookTools
{
    public const float DrillSpeed = 15f;
    public const float MinimumBurst = 0.2f;
    public const float ProtectionSeconds = 0.35f;

    public enum Contact { Drill, Zap, Pass, Catch, Shark }

    public EquipmentItem Drill { get; }
    public EquipmentItem Fan { get; }
    public float Fuel { get; private set; }
    public bool FanReady { get; private set; }
    public bool Protected => _protection > 0f;
    private float _burst;
    private float _protection;
    private bool _held;

    public HookTools(EquipmentItem drill, EquipmentItem fan)
    {
        Drill = drill;
        Fan = fan;
        Fuel = drill.Value;
        FanReady = fan.Value > 0f;
    }

    /// <summary>Seconds under power this frame. A short tap spends at least one burst, up to remaining fuel.</summary>
    public float Advance(float seconds, bool held)
    {
        _protection = Math.Max(0f, _protection - seconds);
        if (held && !_held)
        {
            _burst = MinimumBurst;
        }

        _held = held;
        var powered = Math.Min(Fuel, held ? seconds : Math.Min(_burst, seconds));
        _burst = Math.Max(0f, _burst - seconds);
        Fuel -= powered;
        return powered;
    }

    public Contact OnContact(bool drilling, bool shark)
    {
        if (drilling) return Contact.Drill;
        if (shark) return Contact.Shark;
        if (Protected) return Contact.Pass;
        if (!FanReady) return Contact.Catch;

        FanReady = false;
        _protection = ProtectionSeconds;
        return Contact.Zap;
    }
}
