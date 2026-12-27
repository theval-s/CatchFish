using System;

/// <summary>Release the steering touch before firing. Burst spread grows with shots and recovers at rest.</summary>
public sealed class GunTrigger
{
    private readonly EquipmentItem _gun;
    private bool _waitingForRelease;
    private float _cooldown;
    private float _heat;

    public GunTrigger(EquipmentItem gun, bool steeringHeld)
    {
        _gun = gun;
        _waitingForRelease = steeringHeld;
    }

    public bool Advance(float seconds, bool pressed, bool held, out float spread)
    {
        _waitingForRelease &= held && !pressed;
        if (!_gun.Automatic)
        {
            spread = 0f;
            return pressed;
        }

        var firing = !_waitingForRelease && (pressed || held);
        if (!firing)
        {
            _heat = Math.Max(0f, _heat - seconds * 3f);
        }

        spread = _heat * _gun.MaxSpread;
        _cooldown -= seconds;
        if (!firing)
        {
            _cooldown = Math.Max(0f, _cooldown);
            return false;
        }
        if (_cooldown > 0.00001f)
        {
            return false;
        }

        var interval = 1f / _gun.ShotsPerSecond;
        _cooldown = pressed ? interval : Math.Max(0f, _cooldown + interval);
        _heat = Math.Min(1f, _heat + 0.22f);
        return true;
    }
}
