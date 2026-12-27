#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Checks sight-line hits, explosion damage, chain reactions and run credit against the live roster.</summary>
public class FishingShotTests
{
    private readonly List<Fish> _fish = new List<Fish>();
    private GameConfig _config;
    private FishBehaviorCatalog _behaviors;

    [SetUp]
    public void SetUp()
    {
        _config = Json.Deserialize<GameConfig>(Resources.Load<TextAsset>("LocalGame").text);
        _behaviors = AssetDatabase.LoadAssetAtPath<FishBehaviorCatalog>("Assets/CatchFish/Settings/FishBehaviorCatalog.asset");
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var fish in _fish)
        {
            Object.DestroyImmediate(fish.gameObject);
        }
        _fish.Clear();
    }

    [TestCase("pm", 1)]
    [TestCase("kedr", 2)]
    [TestCase("akm", 3)]
    public void BulletHitsOnlyAlignedFishBeyondAimInDistanceOrder(string gunId, int count)
    {
        var gun = EquipmentCatalog.Find(gunId);
        var shot = new FishingShot();
        var far = Add("f11", 0f, 8f);
        var second = Add("f11", 0.1f, 5f);
        var first = Add("f11", 0f, 3f);
        var third = Add("f11", 0f, 6f);
        var before = Add("f11", 0f, 1f);
        var beside = Add("f11", 1f, 4f);
        Assert.That(shot.Resolve(_fish, gun, Vector2.zero, Vector2.up * 10f, 0.32f, 3f), Is.Empty);
        var hits = shot.Resolve(_fish, gun, Vector2.zero, first.Position, 0.32f, 3f);
        Assert.That(hits.Select(h => h.Target), Is.EqualTo(new[] { first, second, third }.Take(count)));
        Assert.That(hits.All(h => h.Target.HitsLeft == 16 - gun.Damage), Is.True);
        Assert.That(new[] { before, far, beside }.All(f => f.HitsLeft == 16), Is.True);
    }

    [Test]
    public void BlastHurtsSurvivorsAndCreditsKillsIncludingNegativeAndShockedValues()
    {
        var bomb = Add("f13", 0f, 4f);
        var bream = Add("f2", -1f, 4f);
        var carp = Add("f5", 2f, 4f);
        var distant = Add("f1", 0f, 8f);
        Add("f3", 1f, 4f).Shock();
        Add("f6", -2.5f, 4f);
        var session = new FishingSessionState();
        var hits = new FishingShot().Resolve(_fish, EquipmentCatalog.Find("pm"), Vector2.zero, bomb.Position, 0.32f, 3f);
        foreach (var hit in hits.Where(h => h.Lethal))
        {
            session.RecordKill(hit.Target.Type, hit.Target.IsShocked);
        }

        Assert.That(bream.HitsLeft, Is.EqualTo(1));
        Assert.That(carp.HitsLeft, Is.EqualTo(6));
        Assert.That(bream.VerticalSpeed, Is.Positive);
        Assert.That(carp.VerticalSpeed, Is.Positive);
        Assert.That(distant.HitsLeft, Is.EqualTo(3));
        Assert.That(session.Shot, Is.EqualTo(3));
        Assert.That(session.ShotFish.Keys, Is.EquivalentTo(new[] { "f13", "f3", "f6" }));
        Assert.That(session.ShockedFish["f3"], Is.EqualTo(1));
        Assert.That(session.Earnings, Is.EqualTo(2 - 10));
    }

    [Test]
    public void PiercedBombChainsOncePerBombAndSkipsFallenAndAlreadyKilledFish()
    {
        var first = Add("f1", 0f, 0.5f);
        Add("f13", 0f, 1.5f);
        Add("f13", 2.5f, 1.5f);
        var jelly = Add("f6", 2.5f, 4f);
        var fallen = Add("f1", 0f, -0.1f);
        var grouper = Add("f11", 1.25f, 1.5f);
        var hits = new FishingShot().Resolve(_fish, EquipmentCatalog.Find("akm"), Vector2.zero, first.Position, 0.32f, 3f);

        Assert.That(hits.Count(h => h.Lethal), Is.EqualTo(4));
        Assert.That(hits.Where(h => h.Lethal).Select(h => h.Target), Is.Unique);
        Assert.That(jelly.HitsLeft, Is.Zero);
        Assert.That(fallen.HitsLeft, Is.EqualTo(3));
        Assert.That(grouper.HitsLeft, Is.EqualTo(10));
    }

    private Fish Add(string id, float x, float y)
    {
        var fish = new GameObject(id).AddComponent<Fish>();
        _fish.Add(fish);
        fish.Init(_config.Fish.Single(type => type.Id == id), new FishSkin(), 1f, 3f, _behaviors.Get(id));
        fish.Launch(new Vector2(x, y), Vector2.down, -5f);
        return fish;
    }
}
#endif
