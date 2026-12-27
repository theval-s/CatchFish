using System.Collections.Generic;
using UnityEngine;

/// <summary>Resolves one bullet and any resulting explosions before the controller removes dead fish.</summary>
public sealed class FishingShot
{
    public readonly struct Hit
    {
        public readonly Fish Target;
        public readonly Vector2 Point;
        public readonly bool Lethal;
        public readonly bool FromBlast;

        public Hit(Fish target, Vector2 point, bool lethal, bool fromBlast)
        {
            Target = target;
            Point = point;
            Lethal = lethal;
            FromBlast = fromBlast;
        }
    }

    private readonly List<Hit> _hits = new List<Hit>();

    /// <summary>Applies damage in order. The returned list is reused on the next shot.</summary>
    public IReadOnlyList<Hit> Resolve(List<Fish> airborne, EquipmentItem gun, Vector2 origin, Vector2 point,
        float shotRadius, float blastRadius)
    {
        _hits.Clear();
        Fish first = null;
        var nearest = float.PositiveInfinity;
        foreach (var fish in airborne)
        {
            var distance = (fish.Position - point).sqrMagnitude;
            var reach = shotRadius + fish.Radius;
            if (CanHit(fish) && distance <= reach * reach && distance < nearest)
            {
                first = fish;
                nearest = distance;
            }
        }

        // A miss stays a miss, even when other fish are somewhere along the sight line.
        if (first == null)
        {
            return _hits;
        }

        _hits.Add(new Hit(first, point, first.TryShoot(gun.Damage), false));
        var direction = (point - origin).normalized;
        if (gun.Pierce > 0 && direction != Vector2.zero)
        {
            Pierce(airborne, gun, point, direction, shotRadius * 0.5f);
        }

        // New bomb kills append to this same queue. A dead fish can never trigger or pay twice.
        for (var i = 0; i < _hits.Count; i++)
        {
            var hit = _hits[i];
            if (hit.Lethal && hit.Target.Type.IsKind(FishKinds.Bomb))
            {
                Explode(airborne, hit.Target.Position, blastRadius);
            }
        }
        return _hits;
    }

    private void Pierce(List<Fish> airborne, EquipmentItem gun, Vector2 point, Vector2 direction, float padding)
    {
        var normal = Vector2.Perpendicular(direction);
        var first = _hits[0].Target.Position;
        for (var i = 0; i < gun.Pierce; i++)
        {
            Fish next = null;
            var nearest = float.PositiveInfinity;
            foreach (var fish in airborne)
            {
                var ahead = Vector2.Dot(fish.Position - first, direction);
                if (ahead < 0f || ahead >= nearest || !CanHit(fish) || AlreadyHit(fish))
                {
                    continue;
                }
                if (Mathf.Abs(Vector2.Dot(fish.Position - point, normal)) <= fish.Radius + padding)
                {
                    next = fish;
                    nearest = ahead;
                }
            }

            if (next == null)
            {
                break;
            }
            var impact = point + direction * Vector2.Dot(next.Position - point, direction);
            _hits.Add(new Hit(next, impact, next.TryShoot(gun.Damage), false));
        }
    }

    private bool AlreadyHit(Fish fish)
    {
        foreach (var hit in _hits)
        {
            if (hit.Target == fish)
            {
                return true;
            }
        }
        return false;
    }

    private void Explode(List<Fish> airborne, Vector2 center, float radius)
    {
        foreach (var fish in airborne)
        {
            var distance = Vector2.Distance(fish.Position, center);
            if (CanHit(fish) && distance <= radius + fish.Radius)
            {
                var damage = distance <= radius * 0.5f ? 3 : 2;
                _hits.Add(new Hit(fish, center, fish.TryShoot(damage), true));
            }
        }
    }

    private static bool CanHit(Fish fish) =>
        fish.State == FishState.Airborne && fish.HitsLeft > 0 && !fish.HasFallenIntoWater;
}
