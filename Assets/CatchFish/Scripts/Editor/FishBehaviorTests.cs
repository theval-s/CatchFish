#if UNITY_INCLUDE_TESTS
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Regression checks for cycle integration, targeting, formations, armor and swimming cleanup.</summary>
public class FishBehaviorTests
{
    [Test]
    public void MissingSettingsCruiseAtTheConfiguredSpeed()
    {
        var behavior = new FishSwimmingBehavior();
        behavior.Reset(null, -1f, null);
        behavior.Advance(100f, 2f, true, 0f, 0f, out var x, out var y);
        Assert.That(x, Is.EqualTo(-200f));
        Assert.That(y, Is.Zero);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
        Assert.That(behavior.Scale, Is.EqualTo(1f));
    }

    [Test]
    public void BurstAdvancesThroughWarningActiveRecoveryAndCruise()
    {
        var behavior = NewBehavior(Cycle(FishSwimPattern.TimedBurst));
        Advance(behavior, 1.125f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Warning));
        Assert.That(behavior.WarningProgress, Is.EqualTo(0.5f).Within(0.0001f));
        Advance(behavior, 0.125f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Active));
        Advance(behavior, 0.5f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Recovery));
        Advance(behavior, 0.75f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
    }

    [Test]
    public void OvershootIntegratesAllCrossedPhasesInsteadOfExtendingTheBurst()
    {
        var settings = Cycle(FishSwimPattern.TimedBurst);
        var coarse = NewBehavior(settings);
        coarse.Advance(2f, 1f, false, 0f, 0f, out var coarseX, out _);
        // 1 second cruise + .25 warning at .2 speed + .5 burst at x3 + .25 recovery.
        Assert.That(coarseX, Is.EqualTo(2.8f).Within(0.0001f));
        var fine = NewBehavior(settings);
        var fineX = 0f;
        for (var i = 0; i < 200; i++)
        {
            fine.Advance(0.01f, 1f, false, 0f, 0f, out var x, out _);
            fineX += x;
        }

        Assert.That(coarseX, Is.EqualTo(fineX).Within(0.0001f));
        Assert.That(coarse.Phase, Is.EqualTo(fine.Phase));
    }

    [Test]
    public void LungeOnlyTriggersOnActiveNearbyHookAndLocksDirectionAtWarning()
    {
        var behavior = NewBehavior(Cycle(FishSwimPattern.HookLunge));
        behavior.Advance(1f, 1f, false, 1f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
        behavior.Advance(1f, 1f, true, 4f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
        behavior.Advance(0.25f, 1f, true, 0f, -1f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Active));
        behavior.Advance(0.5f, 1f, true, 1f, 0f, out var x, out var y);
        Assert.That(x, Is.Zero.Within(0.0001f));
        Assert.That(y, Is.EqualTo(-1.5f).Within(0.0001f));
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Recovery));
        behavior.Advance(0.5f, 1f, true, 1f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Recovery));
        behavior.Advance(0.25f, 1f, true, 1f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
        behavior.Advance(0.01f, 1f, true, 1f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Warning));
    }

    [TestCase(FishSwimPattern.TimedBurst)]
    [TestCase(FishSwimPattern.Inflation)]
    [TestCase(FishSwimPattern.HookLunge)]
    public void CancelClearsTimersWarningInflationAndMovement(FishSwimPattern pattern)
    {
        var behavior = NewBehavior(Cycle(pattern));
        behavior.Advance(pattern == FishSwimPattern.HookLunge ? 0.3f : 1.3f, 1f, true, 1f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Active));
        behavior.Cancel();
        behavior.Advance(20f, 1f, true, 0f, 1f, out var x, out var y);
        Assert.That(x, Is.Zero);
        Assert.That(y, Is.Zero);
        Assert.That(behavior.WarningProgress, Is.Zero);
        Assert.That(behavior.Scale, Is.EqualTo(1f));
        Assert.That(behavior.WaveOffset, Is.Zero);
        behavior.Reset(Cycle(pattern), 1f, () => 0f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void LungeTriggersAtRangeEntryAndAgainWhenRecoveryExpiresMidStep(float direction)
    {
        var behavior = new FishSwimmingBehavior();
        behavior.Reset(Cycle(FishSwimPattern.HookLunge), direction, null);
        // Start outside range, cruise for 1 second, then spend .125 seconds warning.
        behavior.Advance(1.125f, 1f, true, direction * 3f, 0f, out var x, out var y);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Warning));
        Assert.That(behavior.WarningProgress, Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(x, Is.EqualTo(direction * 1.025f).Within(0.0001f));
        Assert.That(y, Is.Zero);
        // The next step crosses active + recovery, then must immediately retarget in cruise.
        behavior.Advance(1.5f, 1f, true, direction * 3f, 0f, out _, out _);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Warning));
        Assert.That(behavior.WarningProgress, Is.EqualTo(0.5f).Within(0.0001f));
        // Hook movement after warning starts cannot redirect the active lunge.
        behavior.Advance(0.25f, 1f, true, -direction, 1f, out x, out y);
        Assert.That(x, Is.EqualTo(direction * 0.4f).Within(0.0001f));
        Assert.That(y, Is.Zero);
    }

    [Test]
    public void InflationIsTelegraphedAndEndsBeforeRecovery()
    {
        var behavior = NewBehavior(Cycle(FishSwimPattern.Inflation));
        Advance(behavior, 1.125f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Warning));
        Assert.That(behavior.Scale, Is.EqualTo(1f));
        Advance(behavior, 0.125f);
        Assert.That(behavior.Scale, Is.EqualTo(1.65f).Within(0.0001f));
        Advance(behavior, 0.5f);
        Assert.That(behavior.Scale, Is.EqualTo(1f));
    }

    [Test]
    public void WaveIsBoundedAndHasNoAccumulatingVerticalDrift()
    {
        var settings = Cycle(FishSwimPattern.Wave);
        Set(settings, "waveAmplitude", 0.45f);
        Set(settings, "wavePeriod", 4f);
        var behavior = NewBehavior(settings);
        Advance(behavior, 1f);
        Assert.That(behavior.WaveOffset, Is.EqualTo(0.45f).Within(0.0001f));
        Advance(behavior, 2f);
        Assert.That(behavior.WaveOffset, Is.EqualTo(-0.45f).Within(0.0001f));
        Advance(behavior, 397f);
        Assert.That(behavior.WaveOffset, Is.Zero.Within(0.0001f));
    }

    [Test]
    public void ZeroAndReversedRangesCannotStallTheCycle()
    {
        var settings = Cycle(FishSwimPattern.TimedBurst);
        Set(settings, "idleMin", 0f);
        Set(settings, "idleMax", 0f);
        Set(settings, "warningSeconds", 0f);
        Set(settings, "activeSeconds", 0f);
        Set(settings, "recoverySeconds", 0f);
        var behavior = NewBehavior(settings);
        behavior.Advance(1f, 1f, false, 0f, 0f, out var x, out _);
        Assert.That(float.IsNaN(x) || float.IsInfinity(x), Is.False);
        Set(settings, "idleMin", 4f);
        Set(settings, "idleMax", 2f);
        behavior.Reset(settings, 1f, () => 0f);
        Advance(behavior, 1.9f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
        behavior.Reset(settings, 1f, () => 1f);
        Advance(behavior, 3.9f);
        Assert.That(behavior.Phase, Is.EqualTo(FishSwimPhase.Cruise));
        Advance(behavior, 0.101f);
        Assert.That(behavior.Phase, Is.Not.EqualTo(FishSwimPhase.Cruise));
    }

    [Test]
    public void SchoolFitsCanvasWidthAndPreservesALaneAcrossWrapping()
    {
        const float bodyWidth = 0.6f * 1.5f;
        const float spacing = bodyWidth + 0.2f;
        const float span = 3f + bodyWidth * 0.5f * 1.08f;
        var count = FishSchoolLayout.FitCount(5, span, spacing, 1.2f);
        Assert.That(count, Is.InRange(3, 5));
        Assert.That(2f * span - (count - 1) * spacing - bodyWidth, Is.GreaterThanOrEqualTo(1.2f));
        var first = FishSchoolLayout.Wrap(200f, span);
        var second = FishSchoolLayout.Wrap(200f + spacing, span);
        var distance = second - first;
        if (distance < 0f)
        {
            distance += 2f * span;
        }

        Assert.That(distance, Is.EqualTo(spacing).Within(0.0001f));
        Assert.That(FishSchoolLayout.FitCount(5, 0f, 0f, 0f), Is.EqualTo(1));
        Assert.That(FishSchoolLayout.Wrap(123f, 0f), Is.InRange(-0.011f, 0.011f));
    }

    [Test]
    public void ArmorReportsExactlyOneLethalHitAndResets()
    {
        var armor = new FishArmor();
        armor.Reset(3);
        Assert.That(armor.TryHit(), Is.False);
        var firstDamage = armor.Damage;
        Assert.That(armor.HitsLeft, Is.EqualTo(2));
        Assert.That(armor.TryHit(), Is.False);
        Assert.That(armor.Damage, Is.GreaterThan(firstDamage));
        Assert.That(armor.HitsLeft, Is.EqualTo(1));
        Assert.That(armor.TryHit(), Is.True);
        Assert.That(armor.TryHit(), Is.False);
        Assert.That(armor.TryHit(), Is.False);
        armor.Reset(0);
        Assert.That(armor.HitsLeft, Is.EqualTo(1));
        Assert.That(armor.TryHit(), Is.True);
    }

    [Test]
    [Category("Unity")]
    public void CatalogCoversTheRosterAndUnknownIdsCruise()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<FishBehaviorCatalog>("Assets/CatchFish/Settings/FishBehaviorCatalog.asset");
        Assert.That(catalog, Is.Not.Null);
        Assert.That(catalog.Get("old-unknown-id").Pattern, Is.EqualTo(FishSwimPattern.Cruise));
        foreach (var id in new[] { "f1", "f2", "f5", "f7" })
        {
            Assert.That(catalog.Get(id).Pattern, Is.EqualTo(FishSwimPattern.Cruise), id);
        }
        Assert.That(catalog.Get("f3").School, Is.True);
        Assert.That(catalog.Get("f4").Pattern, Is.EqualTo(FishSwimPattern.TimedBurst));
        Assert.That(catalog.Get("f6").WaveAmplitude, Is.EqualTo(0.25f));
        Assert.That(catalog.Get("f8").WaveAmplitude, Is.EqualTo(0.45f));
        Assert.That(catalog.Get("f9").Pattern, Is.EqualTo(FishSwimPattern.Inflation));
        Assert.That(catalog.Get("f10").Pattern, Is.EqualTo(FishSwimPattern.HookLunge));
        Assert.That(catalog.Get("f11").AirborneHits, Is.EqualTo(16));
        Assert.That(catalog.Get("f12").SpeedMultiplier, Is.EqualTo(3.5f));
        Assert.That(catalog.Get("f13").AirborneHits, Is.EqualTo(1), "Bomb Fish detonate on the first hit.");
    }

    [Test]
    [Category("Unity")]
    public void HookContactFollowsTheBendAndSweepsPastFishWithoutCatchingNeighbors()
    {
        var hook = new GameObject("Contact test").AddComponent<Hook>();
        var skin = AssetDatabase.LoadAssetAtPath<FishSkinCatalog>("Assets/CatchFish/Settings/FishSkinCatalog.asset").Get("f1");
        var fish = NewFish(new FishType { Size = 0.6f, MaxDepth = 100f, SwimSpeed = 1f }, skin, 1f, null);
        try
        {
            hook.SetDepth(10f);
            fish.transform.position = new Vector2(0.65f, -10f);
            Assert.That(hook.IsTouching(fish), Is.False);
            fish.transform.position = new Vector2(0.35f, -10f);
            Assert.That(hook.IsTouching(fish), Is.True);
            fish.transform.position = new Vector2(0f, -10f);
            Assert.That(fish.TouchesHook(new Vector2(0f, -11f), Vector2.down * 2f, 0.14f), Is.True);
            Assert.That(fish.TouchesHook(new Vector2(0.65f, -9f), Vector2.up * 2f, 0.14f), Is.False);

            fish.transform.position = new Vector2(3.4f, -10f);
            fish.Swim(0.25f, Vector2.zero, false);
            Assert.That(fish.Position.x, Is.Negative);
            Assert.That(hook.IsTouching(fish), Is.False, "Wrapping must not sweep through the center.");
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
            Object.DestroyImmediate(hook.gameObject);
        }
    }

    [Test]
    [Category("Unity")]
    public void HookAndDirectLaunchRestoreRadiusTintAndScale()
    {
        // Fish aren't pooled, so each scenario gets a fresh fish.
        var type = new FishType { Size = 1f, SwimSpeed = 1f, MinDepth = 0f, MaxDepth = 100f };
        var skin = new FishSkin { color = Color.cyan };
        var hooked = NewFish(type, skin, 1f, Cycle(FishSwimPattern.Inflation));
        var warnedThenLaunched = NewFish(type, skin, -1f, Cycle(FishSwimPattern.TimedBurst));
        var inflatedThenLaunched = NewFish(type, skin, 1f, Cycle(FishSwimPattern.Inflation));
        var hook = new GameObject("Behavior test hook");
        try
        {
            var scale = hooked.transform.localScale;
            hooked.Swim(1.3f, Vector2.zero, false);
            Assert.That(hooked.Radius, Is.EqualTo(0.825f).Within(0.0001f));
            hooked.AttachToHook(hook.transform, Vector3.zero);
            Assert.That(hooked.Radius, Is.EqualTo(0.5f));
            Assert.That(hooked.transform.localScale, Is.EqualTo(scale));
            Assert.That(hooked.GetComponent<SpriteRenderer>().color, Is.EqualTo(skin.color));
            hooked.Swim(100f, Vector2.zero, true);
            Assert.That(hooked.Radius, Is.EqualTo(0.5f));

            warnedThenLaunched.Swim(1.125f, Vector2.zero, false);
            Assert.That(warnedThenLaunched.GetComponent<SpriteRenderer>().color, Is.Not.EqualTo(skin.color));
            warnedThenLaunched.Launch(Vector2.zero, Vector2.up, -5f);
            Assert.That(warnedThenLaunched.transform.localScale, Is.EqualTo(scale));
            Assert.That(warnedThenLaunched.GetComponent<SpriteRenderer>().color, Is.EqualTo(skin.color));
            Assert.That(warnedThenLaunched.GetComponent<SpriteRenderer>().flipX, Is.True);
            Assert.That(warnedThenLaunched.Radius, Is.EqualTo(0.5f));

            inflatedThenLaunched.Swim(1.3f, Vector2.zero, false);
            inflatedThenLaunched.Launch(Vector2.zero, Vector2.up, -5f);
            Assert.That(inflatedThenLaunched.Radius, Is.EqualTo(0.5f));
            Assert.That(inflatedThenLaunched.transform.localScale, Is.EqualTo(scale));
        }
        finally
        {
            Object.DestroyImmediate(hooked.gameObject);
            Object.DestroyImmediate(warnedThenLaunched.gameObject);
            Object.DestroyImmediate(inflatedThenLaunched.gameObject);
            Object.DestroyImmediate(hook);
        }
    }

    [Test]
    [Category("Unity")]
    public void SwimPoseFollowsPhaseChangesAndReturnsToBase()
    {
        var skin = new FishSkin { color = Color.cyan };
        var fish = NewFish(new FishType { Size = 1f, SwimSpeed = 1f, MaxDepth = 100f }, skin, 1f,
            Cycle(FishSwimPattern.Inflation));
        try
        {
            var renderer = fish.GetComponent<SpriteRenderer>();
            var scale = fish.transform.localScale;
            // Cycle: cruise until 1, warning until 1.25, inflated until 1.75, then recovery.
            fish.Swim(1.125f, Vector2.zero, false);
            Assert.That(renderer.color, Is.Not.EqualTo(skin.color));
            var squash = fish.transform.localScale;
            Assert.That(squash, Is.Not.EqualTo(scale));
            fish.Swim(0.05f, Vector2.zero, false);
            Assert.That(fish.transform.localScale, Is.Not.EqualTo(squash), "The warning squash animates");
            fish.Swim(0.2f, Vector2.zero, false);
            Assert.That(renderer.color, Is.EqualTo(skin.color));
            Assert.That(fish.transform.localScale, Is.EqualTo(scale * 1.65f));
            Assert.That(fish.Radius, Is.EqualTo(0.825f).Within(0.0001f));
            fish.Swim(0.5f, Vector2.zero, false);
            Assert.That(fish.transform.localScale, Is.EqualTo(scale));
            Assert.That(fish.Radius, Is.EqualTo(0.5f));
            Assert.That(renderer.flipX, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
        }
    }

    [Test]
    [Category("Unity")]
    public void WaveStaysBelowWaterAndInsideItsConfiguredDepthBand()
    {
        var fishObject = new GameObject("Wave test fish", typeof(SpriteRenderer), typeof(Fish));
        try
        {
            var fish = fishObject.GetComponent<Fish>();
            var type = new FishType { Size = 0.2f, SwimSpeed = 1f, MinDepth = 0f, MaxDepth = 1f };
            fish.transform.position = new Vector3(0f, -0.15f);
            fish.Init(type, new FishSkin(), 1f, 3f, Cycle(FishSwimPattern.Wave));
            for (var i = 0; i < 1000; i++)
            {
                fish.Swim(0.1f, Vector2.zero, false);
                Assert.That(fish.Position.y + fish.Radius, Is.LessThanOrEqualTo(0.0001f));
                Assert.That(fish.Position.y - fish.Radius, Is.GreaterThanOrEqualTo(-1.0001f));
            }
        }
        finally
        {
            Object.DestroyImmediate(fishObject);
        }
    }

    [TestCase(-0.1f)]
    [TestCase(-1.9f)]
    [Category("Unity")]
    public void InflatedBodyStaysInsideDepthBandAtBothEdges(float spawnY)
    {
        var fishObject = new GameObject("Puffer depth test", typeof(SpriteRenderer), typeof(Fish));
        try
        {
            var fish = fishObject.GetComponent<Fish>();
            fish.transform.position = new Vector3(0f, spawnY);
            fish.Init(new FishType { Size = 1f, MinDepth = 0f, MaxDepth = 2f },
                new FishSkin(), 1f, 3f, Cycle(FishSwimPattern.Inflation));
            fish.Swim(1.3f, Vector2.zero, false);
            Assert.That(fish.Radius, Is.EqualTo(0.825f).Within(0.0001f));
            Assert.That(fish.Position.y + fish.Radius, Is.LessThanOrEqualTo(0.0001f));
            Assert.That(fish.Position.y - fish.Radius, Is.GreaterThanOrEqualTo(-2.0001f));
        }
        finally
        {
            Object.DestroyImmediate(fishObject);
        }
    }

    [Test]
    [Category("Unity")]
    public void ArmoredFishShowsTwoDistinctDamageStatesAndOneLethalHit()
    {
        var fishObject = new GameObject("Armor test fish", typeof(SpriteRenderer), typeof(Fish));
        try
        {
            var fish = fishObject.GetComponent<Fish>();
            var settings = new FishBehaviorSettings();
            Set(settings, "airborneHits", 3);
            fish.Init(new FishType { Size = 1f, MaxDepth = 100f }, new FishSkin(), 1f, 3f, settings);
            Assert.That(fish.TryShoot(), Is.False);
            Assert.That(fish.HitsLeft, Is.EqualTo(3));
            fish.Launch(Vector2.zero, Vector2.up, -5f);
            Assert.That(fish.TryShoot(), Is.False);
            Set(fish, "_damageFlash", 0f);
            Invoke(fish, "ApplyDamageVisual");
            var firstColor = fishObject.GetComponent<SpriteRenderer>().color;
            var firstScale = fish.transform.localScale;
            Assert.That(fish.TryShoot(), Is.False);
            Set(fish, "_damageFlash", 0f);
            Invoke(fish, "ApplyDamageVisual");
            Assert.That(fishObject.GetComponent<SpriteRenderer>().color, Is.Not.EqualTo(firstColor));
            Assert.That(fish.transform.localScale, Is.Not.EqualTo(firstScale));
            Assert.That(fish.Radius, Is.EqualTo(0.5f));
            Assert.That(fish.TryShoot(), Is.True);
            Assert.That(fish.TryShoot(), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(fishObject);
        }
    }

    [TestCase(0.4f, false, false)]
    [TestCase(2.3f, true, false)]
    [TestCase(1.7f, false, true)]
    [TestCase(0.7f, true, true)]
    [Category("Unity")]
    public void MouthRemainsOnMovingHookWithOffsetSpritePivotAndMirroring(float size, bool flipX, bool flipY)
    {
        var fishObject = new GameObject("Mouth anchor test", typeof(SpriteRenderer), typeof(Fish));
        var hook = new GameObject("Moving mouth anchor");
        var texture = new Texture2D(128, 64);
        // An off-center pivot and a rect smaller than the texture expose bounds/texture-size mistakes.
        var sprite = Sprite.Create(texture, new Rect(12f, 8f, 100f, 40f), new Vector2(0.23f, 0.72f), 40f);
        var randomState = UnityEngine.Random.state;
        try
        {
            var fish = fishObject.GetComponent<Fish>();
            var renderer = fishObject.GetComponent<SpriteRenderer>();
            var skin = new FishSkin { sprite = sprite };
            fish.Init(new FishType { Size = size, MaxDepth = 100f }, skin, flipX ? -1f : 1f, 10f);
            renderer.flipY = flipY;
            fish.transform.rotation = Quaternion.Euler(0f, 0f, 31f);
            hook.transform.SetPositionAndRotation(new Vector3(2f, -3f, 0f), Quaternion.Euler(0f, 0f, -17f));
            var tip = new Vector3(0.17f, -0.39f, 0f);
            fish.AttachToHook(hook.transform, tip);
            AssertMouthAtAnchor(fish, renderer, skin.MouthPosition, hook.transform.TransformPoint(tip));
            Assert.That(Mathf.DeltaAngle(31f, fish.transform.eulerAngles.z), Is.Zero.Within(0.001f));

            for (var i = 0; i < 180; i++)
            {
                hook.transform.position += new Vector3(0.01f, 0.003f, 0f);
                hook.transform.Rotate(0f, 0f, 0.3f);
                Invoke(fish, "UpdateHookedPose", 1f / 60f);
                AssertMouthAtAnchor(fish, renderer, skin.MouthPosition, hook.transform.TransformPoint(tip));
            }

            // With motion stopped, even mirrored art must settle near its authored head-up direction.
            for (var i = 0; i < 240; i++)
            {
                Invoke(fish, "UpdateHookedPose", 1f / 60f);
                AssertMouthAtAnchor(fish, renderer, skin.MouthPosition, hook.transform.TransformPoint(tip));
            }
            var headUp = flipX ? -skin.HeadUpAngle : skin.HeadUpAngle;
            if (flipY)
            {
                headUp = 180f - headUp;
            }
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(headUp, fish.transform.eulerAngles.z)), Is.LessThan(16f));
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            Object.DestroyImmediate(fishObject);
            Object.DestroyImmediate(hook);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(texture);
        }
    }

    [TestCase("f1")]
    [TestCase("f3")]
    public void CommonFishBounceOnTheFirstPistolHitAndDieOnTheSecond(string id)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<FishBehaviorCatalog>("Assets/CatchFish/Settings/FishBehaviorCatalog.asset");
        var fish = NewFish(new FishType { Id = id, Size = 0.6f, MaxDepth = 100f }, new FishSkin(), 1f, catalog.Get(id));
        try
        {
            var pistol = EquipmentCatalog.Starter(EquipmentSlots.Gun);
            fish.Launch(Vector2.up, Vector2.down, -5f);
            Assert.That(fish.TryShoot(pistol.Damage), Is.False);
            Assert.That(fish.VerticalSpeed, Is.Positive);
            Assert.That(fish.HitsLeft, Is.EqualTo(1));
            Assert.That(fish.TryShoot(pistol.Damage), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
        }
    }

    [TestCase("f4", 1.3f, 5.2f, 8.5f)]
    [TestCase("f2", 1f, 3.2f, 6.5f)]
    [TestCase("f11", 0.75f, 1.8f, 4.5f)]
    public void LargeCatchStaggersPeaksAndSplashesAndLateHitReversesFall(string id, float factor,
        float expectedPeak, float expectedSplash)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<FishBehaviorCatalog>("Assets/CatchFish/Settings/FishBehaviorCatalog.asset");
        var fish = NewFish(new FishType { Id = id, Size = 0.6f, MaxDepth = 100f }, new FishSkin(), 1f, catalog.Get(id));
        try
        {
            const float launchHeight = 8.5f;
            fish.transform.position = Vector3.up * 2.5f;
            fish.LaunchToLane(0f, launchHeight, -2.6f * 0.64f, 1f);
            var toApex = 2f * launchHeight * factor / fish.VerticalSpeed;
            Assert.That(toApex, Is.EqualTo(expectedPeak).Within(0.01f));
            Invoke(fish, "Fly", toApex);
            Assert.That(fish.Position.y, Is.EqualTo(2.5f + launchHeight * factor).Within(0.001f));
            Assert.That(fish.VerticalSpeed, Is.Zero.Within(0.001f));
            Invoke(fish, "Fly", 2.3f);
            Assert.That(fish.VerticalSpeed, Is.EqualTo(-5.6f).Within(0.001f));
            var remaining = (fish.Position.y - 0.05f) / 5.6f;
            Assert.That(toApex + 2.3f + remaining, Is.EqualTo(expectedSplash).Within(0.3f));
            Invoke(fish, "Fly", remaining);
            Assert.That(fish.HasFallenIntoWater, Is.False);
            Assert.That(fish.TryShoot(), Is.False);
            Assert.That(fish.VerticalSpeed, Is.Positive);
            var bounceSeconds = 2f * fish.VerticalSpeed / 2.6f;
            Invoke(fish, "Fly", bounceSeconds / 2f);
            Assert.That(fish.Position.y, Is.GreaterThan(0.4f));
            Invoke(fish, "Fly", bounceSeconds / 2f);
            Assert.That(fish.Position.y, Is.EqualTo(0.05f).Within(0.005f));
            Invoke(fish, "Fly", 0.1f);
            Assert.That(fish.HasFallenIntoWater, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
        }
    }

    [TestCase(0f)]
    [TestCase(10f)]
    public void RapidHitsCapTheBonusWithoutSlowingTheThrow(float initialSpeed)
    {
        var settings = new FishBehaviorSettings();
        Set(settings, "airborneHits", 8);
        var fish = NewFish(new FishType { Size = 1f, MaxDepth = 100f }, new FishSkin(), 1f, settings);
        try
        {
            fish.Launch(Vector2.up, Vector2.up * initialSpeed, -5f);
            Assert.That(fish.TryShoot(), Is.False);
            Assert.That(fish.VerticalSpeed, Is.GreaterThan(initialSpeed));
            for (var hit = 0; hit < 6; hit++)
            {
                Assert.That(fish.TryShoot(), Is.False);
            }

            var capped = fish.VerticalSpeed;
            Assert.That(capped * capped, Is.EqualTo(initialSpeed * initialSpeed + 16f).Within(0.001f));
            Assert.That(fish.TryShoot(), Is.True);
            Assert.That(fish.VerticalSpeed, Is.EqualTo(capped), "A lethal hit should use the shot exit animation.");
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
        }
    }

    [Test]
    public void FishInTractorBeamStillTakesDamageWithoutMovingOutOfTheBeam()
    {
        var settings = new FishBehaviorSettings();
        Set(settings, "airborneHits", 4);
        var fish = NewFish(new FishType { Size = 0.9f, MaxDepth = 100f }, new FishSkin(), 1f, settings);
        try
        {
            var start = new Vector2(1f, 14f);
            fish.Launch(start, new Vector2(2f, 7f), -5f);
            fish.BeginTractorPull();
            Assert.That(fish.TryShoot(3), Is.False);
            Assert.That(fish.HitsLeft, Is.EqualTo(1));
            Invoke(fish, "Fly", 0.2f);
            Assert.That(fish.Position, Is.EqualTo(start));
            Assert.That(fish.VerticalSpeed, Is.Zero);
            Assert.That(fish.TryShoot(3), Is.True);
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
        }
    }

    [TestCase("standard", 1f)]
    [TestCase("mattress", 1.3f)]
    [TestCase("uaz", 1.7f)]
    public void SpringMultipliesApexHeightAndFishFanOutBeforeTheApex(string spring, float multiplier)
    {
        var settings = new FishBehaviorSettings();
        Set(settings, "airborneHits", 2);
        var fish = NewFish(new FishType { Size = 0.6f, MaxDepth = 100f }, new FishSkin(), 1f, settings);
        try
        {
            const float launchHeight = 8.5f;
            const float gravity = -2.6f;
            fish.transform.position = new Vector3(1f, 3f, 0f);
            fish.LaunchToLane(-2f, launchHeight * EquipmentCatalog.Find(spring).Value, gravity, 1f);
            var speed = fish.VerticalSpeed;
            Assert.That(fish.Position.x, Is.EqualTo(1f));
            Invoke(fish, "Fly", 1f);
            Assert.That(fish.Position.x, Is.InRange(-2f, -1f));
            Invoke(fish, "Fly", speed / -gravity - 1f);
            Assert.That(fish.Position.y, Is.EqualTo(3f + launchHeight * multiplier).Within(0.001f));
            Assert.That(fish.TryShoot(), Is.False);
            Assert.That(fish.VerticalSpeed, Is.EqualTo(Mathf.Sqrt(3.25f)).Within(0.001f),
                "Springs only affect the initial throw.");
        }
        finally
        {
            Object.DestroyImmediate(fish.gameObject);
        }
    }

    [TestCase(0.5625f, 3, 1f)]
    [TestCase(0.45f, 10, 1.7f)]
    public void FixedZoomKeepsTheWholeSplitPlayableUntilSplashdown(float aspect, int count, float spring)
    {
        var root = new GameObject("Camera test");
        root.SetActive(false);
        var rig = new GameObject("Camera");
        rig.transform.SetParent(root.transform);
        var camera = rig.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 6f;
        camera.aspect = aspect;
        var follow = rig.AddComponent<CameraFollow>();
        follow.MinimumHalfWidth = 3.25f;
        Invoke(follow, "Awake");
        var controller = root.AddComponent<FishingController>();
        Set(controller, "_camera", camera);
        Set(controller, "cameraFollow", follow);
        var fish = (System.Collections.Generic.List<Fish>)typeof(FishingController)
            .GetField("_airborne", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
        try
        {
            for (var i = 0; i < count; i++)
            {
                var settings = new FishBehaviorSettings();
                Set(settings, "weight", i == 0 ? FishWeight.Light : FishWeight.Heavy);
                var member = NewFish(new FishType { Size = 0.6f, MaxDepth = 100f }, new FishSkin(), 1f, settings);
                member.transform.position = Vector2.up * 2.5f;
                member.LaunchToLane(0f, 8.5f * spring, -2.6f * 0.64f, i == 0 ? 1.2f : 0.8f);
                member.transform.SetParent(root.transform);
                fish.Add(member);
            }
            Invoke(follow, "LateUpdate");
            var size = camera.orthographicSize;
            Assert.That(size, Is.EqualTo(Mathf.Max(6f, 3.25f / aspect)).Within(0.001f));
            rig.transform.position = Vector3.up * 3.5f;
            for (var frame = 0; frame < 420; frame++)
            {
                foreach (var member in fish)
                {
                    Invoke(member, "Fly", 1f / 60f);
                }
                Invoke(controller, "FrameCatch");
                Assert.That(camera.orthographicSize, Is.EqualTo(size));
                // Edit mode has no reliable deltaTime. Simulate a damped follow.
                rig.transform.position = Vector3.up * Mathf.Lerp(rig.transform.position.y, follow.TargetY, 0.1f);
                foreach (var member in fish)
                {
                    var offset = member.Position.y - rig.transform.position.y;
                    Assert.That(Mathf.Abs(offset) + member.Radius, Is.LessThan(size));
                }
                if (fish[1].HasFallenIntoWater)
                {
                    break;
                }
            }
            Assert.That(fish[1].HasFallenIntoWater, Is.True);
            Assert.That(fish[1].Position.y, Is.LessThan(0.1f));
            Assert.That(fish[0].VerticalSpeed, Is.Positive);
            Assert.That(fish[0].FlightAltitude, Is.GreaterThan(2f * size));
            Assert.That(fish[0].Position.y, Is.LessThan(fish[0].FlightAltitude));
            Invoke(follow, "LateUpdate");
            Assert.That(camera.orthographicSize, Is.EqualTo(size));
            fish[0].BeginTractorPull();
            var pulled = new Vector2(1f, 14f);
            fish[0].transform.position = pulled;
            rig.transform.position = Vector3.up * 9f;
            Invoke(controller, "FrameCatch");
            Assert.That(follow.TargetY + size, Is.GreaterThan(pulled.y));
            Invoke(fish[0], "Fly", 0.2f);
            Assert.That(fish[0].Position, Is.EqualTo(pulled));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void HighTargetsRemainSeparatedWhenTheWaterAndAWholeThrowShareOneScreen()
    {
        var root = new GameObject("High targets");
        root.SetActive(false);
        try
        {
            var camera = root.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.transform.position = Vector3.up * 3f;
            var controller = root.AddComponent<FishingController>();
            Set(controller, "_camera", camera);
            Set(controller, "cameraFollow", root.AddComponent<CameraFollow>());
            var fish = (System.Collections.Generic.List<Fish>)typeof(FishingController)
                .GetField("_airborne", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
            foreach (var altitude in new[] { 0.1f, 15f, 19f, 23f })
            {
                var member = NewFish(new FishType { Size = 0.6f, MaxDepth = 100f }, new FishSkin(), 1f, null);
                member.Launch(Vector2.up * altitude, Vector2.zero, -2.6f);
                member.transform.SetParent(root.transform, true);
                fish.Add(member);
            }
            Invoke(controller, "FrameCatch");
            Assert.That(fish[0].Position.y, Is.EqualTo(0.1f).Within(0.001f));
            Assert.That(fish[2].Position.y - fish[1].Position.y, Is.GreaterThan(0.8f));
            Assert.That(fish[3].Position.y - fish[2].Position.y, Is.GreaterThan(0.8f));
            Assert.That(fish[3].Position.y, Is.LessThan(8f));
            Assert.That(fish[3].FlightAltitude, Is.EqualTo(23f));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void OneLongStepAcrossApexAndTerminalSpeedMatchesSixtyFps()
    {
        var type = new FishType { Size = 0.6f, MaxDepth = 100f };
        var coarse = NewFish(type, new FishSkin(), 1f, null);
        var fine = NewFish(type, new FishSkin(), 1f, null);
        try
        {
            foreach (var fish in new[] { coarse, fine })
            {
                fish.transform.position = Vector2.up * 2.5f;
                fish.LaunchToLane(2f, 8.5f, -2.6f * 0.64f, 1f);
            }
            Invoke(coarse, "Fly", 6f);
            for (var i = 0; i < 360; i++)
            {
                Invoke(fine, "Fly", 1f / 60f);
            }
            Assert.That(coarse.VerticalSpeed, Is.EqualTo(-5.6f).Within(0.001f));
            Assert.That(fine.VerticalSpeed, Is.EqualTo(coarse.VerticalSpeed).Within(0.001f));
            Assert.That(Vector2.Distance(fine.Position, coarse.Position), Is.LessThan(0.001f));
        }
        finally
        {
            Object.DestroyImmediate(coarse.gameObject);
            Object.DestroyImmediate(fine.gameObject);
        }
    }

    [TestCase(4, 1f, 0.15f)]
    [TestCase(32, 1.25f, 0.2f)]
    public void OneThrowKeepsFishInBoundsAndGivesLargerCatchesMoreTime(int count, float timeScale, float variation)
    {
        var root = new GameObject("Throw test");
        root.SetActive(false);
        var randomState = UnityEngine.Random.state;
        var hook = root.AddComponent<Hook>();
        try
        {
            var controller = root.AddComponent<FishingController>();
            Set(controller, "hook", hook);
            Set(controller, "_fishGravity", -2.6f);
            var session = new FishingSessionState { Spring = EquipmentCatalog.Find("uaz") };
            typeof(FishingController).GetProperty("Session").SetValue(controller, session);
            for (var i = 0; i < count; i++)
            {
                var fish = NewFish(new FishType { Size = 1f, MaxDepth = 100f }, new FishSkin(), 1f, null);
                hook.TryCatch(fish);
            }

            Invoke(controller, "LaunchCatch");
            var left = 0f;
            var right = 0f;
            var slowest = float.PositiveInfinity;
            var fastest = 0f;
            foreach (var fish in hook.Caught)
            {
                Assert.That(fish.State, Is.EqualTo(FishState.Airborne));
                Assert.That(fish.transform.parent, Is.Null);
                slowest = Mathf.Min(slowest, fish.VerticalSpeed);
                fastest = Mathf.Max(fastest, fish.VerticalSpeed);
                var startSpeed = fish.VerticalSpeed;
                Invoke(fish, "Fly", 2f);
                var timeToPeak = 2f * startSpeed / (startSpeed - fish.VerticalSpeed);
                var nominal = Mathf.Sqrt(2f * 8.5f * 1.7f / 2.6f) * timeScale;
                Assert.That(timeToPeak, Is.InRange(nominal * Mathf.Sqrt(1f - variation),
                    nominal * Mathf.Sqrt(1f + variation)));
                Assert.That(Mathf.Abs(fish.Position.x) + fish.Radius, Is.LessThanOrEqualTo(3f));
                left = Mathf.Min(left, fish.Position.x);
                right = Mathf.Max(right, fish.Position.x);
            }
            Assert.That(left, Is.LessThan(-2f));
            Assert.That(right, Is.GreaterThan(2f));
            Assert.That(fastest, Is.GreaterThan(slowest));
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            foreach (var fish in hook.Caught)
            {
                Object.DestroyImmediate(fish.gameObject);
            }
            Object.DestroyImmediate(root);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    [Category("Unity")]
    public void LaunchPreservesLungeFacingAndWorldPose(bool attachFirst)
    {
        var fishObject = new GameObject("Lunge launch test", typeof(SpriteRenderer), typeof(Fish));
        var hook = new GameObject("Lunge launch hook");
        var randomState = UnityEngine.Random.state;
        try
        {
            var fish = fishObject.GetComponent<Fish>();
            var renderer = fishObject.GetComponent<SpriteRenderer>();
            fish.Init(new FishType { Size = 1f, SwimSpeed = 1f, MaxDepth = 100f },
                new FishSkin(), 1f, 10f, Cycle(FishSwimPattern.HookLunge));
            fish.Swim(0.1f, fish.Position + Vector2.left, true);
            Assert.That(renderer.flipX, Is.True, "The lunge must face opposite its spawn direction.");
            fish.transform.rotation = Quaternion.Euler(0f, 0f, 37f);
            if (attachFirst)
            {
                hook.transform.rotation = Quaternion.Euler(0f, 0f, -24f);
                fish.AttachToHook(hook.transform, new Vector3(0.1f, -0.3f, 0f));
                Assert.That(renderer.flipX, Is.True, "Attaching must preserve the lunge facing.");
                Assert.That(Mathf.DeltaAngle(37f, fish.transform.eulerAngles.z), Is.Zero.Within(0.001f));
                Invoke(fish, "UpdateHookedPose", 0.2f);
            }

            var rotation = fish.transform.rotation;
            var from = (Vector2)fish.transform.position;
            fish.Launch(from, new Vector2(2f, 3f), -5f);
            Assert.That(fish.transform.parent, Is.Null);
            Assert.That(Vector2.Distance(fish.Position, from), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(rotation, fish.transform.rotation), Is.LessThan(0.001f));
            Assert.That(renderer.flipX, Is.True, "Launching must preserve the lunge facing.");
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            Object.DestroyImmediate(fishObject);
            Object.DestroyImmediate(hook);
        }
    }

    [Test]
    [Category("Unity")]
    public void AirborneTumblingIsSlowContinuousAndDifferentAcrossFish()
    {
        var fishObjects = new GameObject[6];
        var randomState = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(7321);
            var firstSpeed = 0f;
            var differentiated = false;
            for (var i = 0; i < fishObjects.Length; i++)
            {
                fishObjects[i] = new GameObject("Tumbling test fish", typeof(SpriteRenderer), typeof(Fish));
                var fish = fishObjects[i].GetComponent<Fish>();
                fish.Init(new FishType { Size = 1f, MaxDepth = 100f }, new FishSkin(), 1f, 10f);
                fish.transform.rotation = Quaternion.Euler(0f, 0f, 358f);
                fish.Launch(Vector2.zero, Vector2.up, -5f);
                var previous = fish.transform.eulerAngles.z;
                Invoke(fish, "Fly", 0.1f);
                var step = Mathf.DeltaAngle(previous, fish.transform.eulerAngles.z);
                Assert.That(Mathf.Abs(step), Is.InRange(2.499f, 5.501f));
                if (i == 0)
                {
                    firstSpeed = step;
                }
                else
                {
                    differentiated |= Mathf.Abs(step - firstSpeed) > 0.01f;
                }
                for (var frame = 0; frame < 100; frame++)
                {
                    previous = fish.transform.eulerAngles.z;
                    Invoke(fish, "Fly", 0.1f);
                    Assert.That(Mathf.DeltaAngle(previous, fish.transform.eulerAngles.z), Is.EqualTo(step).Within(0.001f));
                }
            }
            Assert.That(differentiated, Is.True, "A catch should not tumble in lockstep.");
        }
        finally
        {
            UnityEngine.Random.state = randomState;
            foreach (var fishObject in fishObjects)
            {
                if (fishObject != null)
                {
                    Object.DestroyImmediate(fishObject);
                }
            }
        }
    }

    private static void AssertMouthAtAnchor(Fish fish, SpriteRenderer renderer, Vector2 normalizedMouth, Vector3 anchor)
    {
        var sprite = renderer.sprite;
        var pixel = Vector2.Scale(normalizedMouth, sprite.rect.size);
        var local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
        local = Vector2.Scale(local, new Vector2(renderer.flipX ? -1f : 1f, renderer.flipY ? -1f : 1f));
        Assert.That(Vector3.Distance(fish.transform.TransformPoint(local), anchor), Is.LessThan(0.0001f));
    }

    private static FishBehaviorSettings Cycle(FishSwimPattern pattern)
    {
        var settings = new FishBehaviorSettings();
        Set(settings, "pattern", pattern);
        Set(settings, "idleMin", 1f);
        Set(settings, "idleMax", 1f);
        Set(settings, "warningSeconds", 0.25f);
        Set(settings, "activeSeconds", 0.5f);
        Set(settings, "recoverySeconds", 0.75f);
        return settings;
    }

    private static Fish NewFish(FishType type, FishSkin skin, float direction, FishBehaviorSettings settings)
    {
        var fish = new GameObject("Behavior test fish", typeof(SpriteRenderer), typeof(Fish)).GetComponent<Fish>();
        fish.transform.position = new Vector3(0f, -10f);
        fish.Init(type, skin, direction, 3f, settings);
        return fish;
    }

    private static FishSwimmingBehavior NewBehavior(FishBehaviorSettings settings)
    {
        var behavior = new FishSwimmingBehavior();
        behavior.Reset(settings, 1f, () => 0f);
        return behavior;
    }

    private static void Advance(FishSwimmingBehavior behavior, float seconds)
    {
        behavior.Advance(seconds, 1f, false, 0f, 0f, out _, out _);
    }

    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
    }

    private static void Invoke(object target, string name, params object[] arguments)
    {
        target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, arguments);
    }
}
#endif
