#if UNITY_INCLUDE_TESTS
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Checks inventory, shot timing, species HP, and regional spawn variation.</summary>
public class EquipmentTests
{
    [Test]
    public void EveryItemHasArtAndCanBePurchasedDirectlyAndReequippedForFree()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<EquipmentArt>("Assets/CatchFish/Settings/EquipmentArt.asset");
        Assert.That(EquipmentCatalog.Items.Select(item => item.Id), Is.Unique);
        foreach (var item in EquipmentCatalog.Items)
        {
            Assert.That(catalog.Get(item.Id), Is.Not.Null, item.Id);
            if (item.Slot == EquipmentSlots.Gun)
            {
                Assert.That(catalog.Sound(item.Id), Is.Not.Null, item.Id);
            }

            var gear = new EquipmentState();
            var player = new PlayerState();
            var starter = gear.Get(item.Slot);
            if (item.Price > 0)
            {
                Assert.That(gear.TryEquip(item.Id, player), Is.False);
                Assert.That(gear.Get(item.Slot), Is.SameAs(starter));
            }

            player.DirtyRubles = item.Price;
            Assert.That(gear.TryEquip(item.Id, player), Is.True);
            Assert.That(gear.TryEquip(starter.Id, player), Is.True);
            Assert.That(gear.TryEquip(item.Id, player), Is.True);
            Assert.That(gear.Get(item.Slot), Is.SameAs(item));
            Assert.That(player.DirtyRubles, Is.Zero);
            Assert.That(gear.Owned, Is.Unique);
        }
    }

    [TestCase("pm", 1)]
    [TestCase("kedr", 12)]
    [TestCase("akm", 9)]
    public void HoldingSteeringDoesNotFireAndTheFirstFreshPressIsAccurate(string gun, int expected)
    {
        var trigger = new GunTrigger(EquipmentCatalog.Find(gun), true);
        Assert.That(trigger.Advance(1f, false, true, out _), Is.False);
        Assert.That(trigger.Advance(0.01f, false, false, out _), Is.False);
        var shots = 0;
        var spread = 0f;
        for (var frame = 0; frame < 60; frame++)
        {
            if (trigger.Advance(1f / 60f, frame == 0, true, out spread))
            {
                if (shots == 0)
                {
                    Assert.That(spread, Is.Zero);
                }
                shots++;
            }
        }
        Assert.That(shots, Is.EqualTo(expected));
        Assert.That(spread, Is.EqualTo(EquipmentCatalog.Find(gun).MaxSpread));
        trigger.Advance(0.5f, false, false, out _);
        Assert.That(trigger.Advance(0.01f, true, true, out spread), Is.True);
        Assert.That(spread, Is.Zero);
    }

    [Test]
    public void HookMotorFramesAndToolSoundsAreInTheSharedCatalog()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<EquipmentArt>("Assets/CatchFish/Settings/EquipmentArt.asset");
        foreach (var id in new[] { "drill-head", "auger-head", "bit-0", "bit-1", "bubble" })
        {
            Assert.That(catalog.Get(id), Is.Not.Null, id);
        }
        Assert.That(catalog.Sound("drill"), Is.Not.Null);
        Assert.That(catalog.Sound("second-wind"), Is.Not.Null);
    }

    [TestCase("pm", 8)]
    [TestCase("kedr", 16)]
    [TestCase("akm", 6)]
    public void GrouperAwardsExactlyOneKillIncludingOverkill(string gun, int shots)
    {
        var behavior = AssetDatabase.LoadAssetAtPath<FishBehaviorCatalog>("Assets/CatchFish/Settings/FishBehaviorCatalog.asset");
        var armor = new FishArmor();
        armor.Reset(behavior.Get("f11").AirborneHits);
        var damage = EquipmentCatalog.Find(gun).Damage;
        for (var i = 1; i <= shots + 1; i++)
        {
            Assert.That(armor.TryHit(damage), Is.EqualTo(i == shots));
        }
        Assert.That(armor.HitsLeft, Is.Zero);
    }

    [Test]
    public void EveryPistolTapFiresWithoutCooldownButHoldingDoesNotRepeat()
    {
        var trigger = new GunTrigger(EquipmentCatalog.Find("pm"), false);
        Assert.That(trigger.Advance(0f, true, false, out _), Is.True);
        Assert.That(trigger.Advance(0.016f, true, false, out _), Is.True);
        Assert.That(trigger.Advance(0.016f, true, true, out var spread), Is.True);
        Assert.That(trigger.Advance(0.6f, false, true, out _), Is.False);
        Assert.That(spread, Is.Zero);
    }

    [Test]
    public void ExistingFourSlotSavesHaveBothEmptyAttachmentsAndKeepTheirPurchases()
    {
        var old = Json.Deserialize<EquipmentState>("{\"owned\":[\"pm\",\"kedr\",\"braid\"]," +
            "\"equipped\":{\"Guns\":\"kedr\",\"Lines\":\"braid\"}}");
        Assert.That(old.Get(EquipmentSlots.Gun).Id, Is.EqualTo("kedr"));
        Assert.That(old.Get(EquipmentSlots.Line).Value, Is.EqualTo(170));
        var tools = new HookTools(old.Get(EquipmentSlots.Drill), old.Get(EquipmentSlots.Fan));
        Assert.That(old.Owns(tools.Drill.Id) && old.Owns(tools.Fan.Id), Is.True);
        Assert.That(tools.Advance(1f, true), Is.Zero);
        Assert.That(tools.OnContact(false, false), Is.EqualTo(HookTools.Contact.Catch));
    }

    [TestCase("drill", 2f)]
    [TestCase("auger", 5f)]
    public void TapAndHoldSpendOnlyMotorTimeUpToRemainingFuel(string id, float fuel)
    {
        var tools = new HookTools(EquipmentCatalog.Find(id), EquipmentCatalog.Find("bare-line"));
        Assert.That(tools.Advance(1.7f, false), Is.Zero);
        Assert.That(tools.Advance(0.05f, true), Is.EqualTo(0.05f));
        Assert.That(tools.Advance(1f, false), Is.EqualTo(0.15f).Within(0.0001f));
        Assert.That(tools.Advance(0.3f, true), Is.EqualTo(0.3f));
        Assert.That(tools.Advance(0.5f, false), Is.Zero);
        Assert.That(tools.Advance(8f, true), Is.EqualTo(fuel - 0.5f).Within(0.0001f));
        Assert.That(tools.Advance(1f, true), Is.Zero);
        Assert.That(tools.Fuel, Is.Zero);
    }

    [Test]
    public void DrillClearsSharksAndProtectsTheFanWhichOnlyZapsOnce()
    {
        var tools = new HookTools(EquipmentCatalog.Find("drill"), EquipmentCatalog.Find("second-wind"));
        Assert.That(tools.OnContact(true, false), Is.EqualTo(HookTools.Contact.Drill));
        Assert.That(tools.OnContact(true, true), Is.EqualTo(HookTools.Contact.Drill));
        Assert.That(tools.OnContact(false, true), Is.EqualTo(HookTools.Contact.Shark));
        Assert.That(tools.FanReady, Is.True);
        Assert.That(tools.OnContact(false, false), Is.EqualTo(HookTools.Contact.Zap));
        Assert.That(tools.FanReady, Is.False);
        tools.Advance(0.34f, false);
        Assert.That(tools.OnContact(false, false), Is.EqualTo(HookTools.Contact.Pass));
        Assert.That(tools.OnContact(false, true), Is.EqualTo(HookTools.Contact.Shark));
        tools.Advance(0.02f, false);
        Assert.That(tools.OnContact(false, false), Is.EqualTo(HookTools.Contact.Catch));
    }

    [Test]
    public void HookSpeedsFollowDepthAndReelAtAConstantSpeedAfterBraking()
    {
        var root = new GameObject("Hook speeds");
        root.SetActive(false);
        try
        {
            var controller = root.AddComponent<FishingController>();
            var depths = new[] { 0f, 25f, 50f, 100f, 150f, 200f, 400f };
            var speeds = new[] { 4.9f, 5.95f, 7f, 8.5f, 10f, 11f, 11f };
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            float Speed(float seconds) => (float)typeof(FishingController).GetMethod("ReelSpeedAt", flags)
                .Invoke(controller, new object[] { seconds });
            for (var i = 0; i < depths.Length; i++)
            {
                var speed = controller.DescentSpeedAt(depths[i]);
                Assert.That(speed, Is.EqualTo(speeds[i]).Within(0.001f));
                typeof(FishingController).GetField("_entrySpeed", flags).SetValue(controller, speed);
                Assert.That(Speed(0f), Is.EqualTo(-speed));
                Assert.That(Speed(0.12f), Is.EqualTo(-speed * 0.5f).Within(0.001f));
                Assert.That(Speed(0.24f), Is.Zero);
                Assert.That(Speed(0.47f), Is.EqualTo(5.4f).Within(0.001f));
                Assert.That(Speed(1f), Is.EqualTo(10.8f));
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void LargeCatchHasDistinctAttachmentPointsAndCannotCatchTheSameFishTwice()
    {
        var hook = new GameObject("Test hook").AddComponent<Hook>();
        var type = new FishType { Id = "f1", Size = 0.6f, MaxDepth = 50f };
        var skin = AssetDatabase.LoadAssetAtPath<FishSkinCatalog>("Assets/CatchFish/Settings/FishSkinCatalog.asset").Get(type.Id);
        var mouth = (Vector2.Scale(skin.MouthPosition, skin.sprite.rect.size) - skin.sprite.pivot) / skin.sprite.pixelsPerUnit;
        try
        {
            for (var i = 0; i < 64; i++)
            {
                var fish = new GameObject("Test fish").AddComponent<Fish>();
                fish.transform.SetParent(hook.transform);
                fish.Init(type, skin, 1f, 3f);
                Assert.That(hook.TryCatch(fish), Is.True);
                Assert.That(hook.TryCatch(fish), Is.False);
                Assert.That(fish.State, Is.EqualTo(FishState.Hooked));
                var anchor = (Vector2)hook.transform.InverseTransformPoint(fish.transform.TransformPoint(mouth));
                Assert.That(anchor.x, Is.InRange(-0.12f, 0.14f));
                Assert.That(anchor.y, Is.InRange(-0.22f, -0.12f));
            }

            Assert.That(hook.Caught.Count, Is.EqualTo(64));
            Assert.That(hook.Caught.Select(f => f.Position), Is.Unique);
        }
        finally
        {
            Object.DestroyImmediate(hook.gameObject);
        }
    }

    [Test]
    public void RegionalPresetsVaryCommonFishAndPreserveEveryEligibleSpecies()
    {
        var fish = Json.Deserialize<GameConfig>(Resources.Load<TextAsset>("LocalGame").text).Fish;
        var depths = new[] { 35f, 85f, 130f, 225f, 320f };
        for (var i = 0; i < depths.Length; i++)
        {
            Assert.That(DepthPreset.Region(depths[i]), Is.EqualTo(i));
            var pool = fish.Where(f => f.LivesAt(depths[i])).ToArray();
            foreach (var style in new[] { DepthPreset.Style.Heavy, DepthPreset.Style.Migration, DepthPreset.Style.Crossings })
            {
                var preset = new DepthPreset(i, style);
                Assert.That(pool.Any(f => preset.Weight(f) > f.SpawnWeight), Is.True);
                Assert.That(pool.All(f => preset.Weight(f) > 0f), Is.True);
                Assert.That(pool.Where(f => f.IsCollectible).All(f => preset.Weight(f) == f.SpawnWeight), Is.True);
            }
        }
    }
}
#endif
