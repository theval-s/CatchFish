#if UNITY_INCLUDE_TESTS
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

/// <summary>Exercises the local backend through the same contract as the domain services.</summary>
public class LocalProfileTests
{
    private string _directory;
    private DateTime _now;
    private IApiClient _api;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Application.dataPath, "..", "Build", "LocalTests-" + Guid.NewGuid().ToString("N"));
        _now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        _api = Open();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Test]
    public void LocalContentAndNewProfileAreIndependentOfAccounts()
    {
        var config = Result(_api.LoadConfigAsync());
        Assert.That(config.Fish.Count, Is.EqualTo(15));
        Assert.That(config.Fish.Single(f => f.IsKind(FishKinds.Shark)).Value, Is.Zero);
        Assert.That(config.Features.Shop, Is.True);
        Assert.That(config.Features.DailyRewards, Is.False);
        Assert.That(config.DailyRewards.Days.Count, Is.EqualTo(7));
        Assert.That(_api.SupportsAccounts, Is.False);
        var first = Result(_api.LoadProfileAsync());
        Assert.That(first.Quests.Active, Is.EqualTo(config.StartingQuests));
        first.Player.DirtyRubles = 9999;
        Assert.That(Result(_api.LoadProfileAsync()).Player.DirtyRubles, Is.Zero);
        Assert.That(Rejected(_api.ClaimDailyRewardAsync()).Code, Is.EqualTo(ApiException.FeatureOff));
        Assert.Throws<ApiException>(() => _api.StartNewPlayerAsync().GetAwaiter().GetResult());
        Rejected(_api.SetNicknameAsync("a"));
        Result(_api.SetNicknameAsync("  Lake Fisher  "));
        Assert.That(Result(Open().LoadProfileAsync()).Player.Nickname, Is.EqualTo("Lake Fisher"));
    }

    [Test]
    public void DamagedNewestGenerationFallsBackAndCanBeReplaced()
    {
        Result(_api.SetNicknameAsync("First"));
        Result(_api.SetNicknameAsync("Second"));
        var path = Path.Combine(_directory, "profile-0.json");
        File.WriteAllText(path, File.ReadAllText(path).Replace("Second", "Edited"));
        var restored = Open();
        Assert.That(Result(restored.LoadProfileAsync()).Player.Nickname, Is.EqualTo("First"));
        Result(restored.SetNicknameAsync("Recovered"));
        Assert.That(Result(Open().LoadProfileAsync()).Player.Nickname, Is.EqualTo("Recovered"));
    }

    [Test]
    public void UnreadableSavesAndNewerVersionsNeverStartOver()
    {
        Result(_api.SetNicknameAsync("First"));
        var path = Path.Combine(_directory, "profile-0.json");
        File.WriteAllText(path, "{\"version\":2}");
        Assert.That(Rejected(Open().LoadProfileAsync()).Code, Is.EqualTo("save_version"));
        Assert.That(File.ReadAllText(path), Is.EqualTo("{\"version\":2}"));
        File.WriteAllText(path, "{");
        File.WriteAllText(Path.Combine(_directory, "profile-1.json"), "null");
        Assert.That(Rejected(Open().LoadProfileAsync()).Code, Is.EqualTo("save_corrupt"));
        Assert.That(File.ReadAllText(path), Is.EqualTo("{"));
    }

    [Test]
    public void WriteFailureLeavesBothPublishedAndPersistedBalancesUnchanged()
    {
        CatchCarp(1);
        var blocked = Path.Combine(_directory, "profile-1.json.tmp");
        Directory.CreateDirectory(blocked);
        Assert.That(Rejected(_api.BuyGearAsync("mono")).Code, Is.EqualTo("save_io"));
        Directory.Delete(blocked);
        Assert.That(Result(_api.LoadProfileAsync()).Equipment.Owns("mono"), Is.False);
        Assert.That(Result(Open().LoadProfileAsync()).Player.DirtyRubles, Is.EqualTo(50));
    }

    [Test]
    public void RunValidationPayoutAndQuestSpendingAreAtomic()
    {
        Rejected(_api.CompleteQuestAsync(1));
        var run = Result(_api.StartRunAsync()).ActiveRun;
        var result = new RunResult { RunId = run.Id, ShotFish = { ["f5"] = 2 }, ShockedFish = { ["f5"] = 3 } };
        Rejected(_api.CompleteRunAsync(result));
        result.ShockedFish["f5"] = 1;
        var paid = Result(_api.CompleteRunAsync(result));
        Assert.That(paid.Player.DirtyRubles, Is.EqualTo(75));
        Assert.That(paid.Player.RunsCompleted, Is.EqualTo(1));
        Assert.That(paid.ActiveRun, Is.Null);
        Rejected(Open().CompleteRunAsync(result));
        var completed = Result(_api.CompleteQuestAsync(1));
        Assert.That(completed.Player.GetResource("f5"), Is.EqualTo(1));
        Assert.That(completed.Quests.Active, Is.EqualTo(new[] { 2 }));
        Rejected(_api.CompleteQuestAsync(1));
        Rejected(_api.CompleteQuestAsync(2));
        Assert.That(Result(_api.LoadProfileAsync()).Player.GetResource("f5"), Is.EqualTo(1));
    }

    [Test]
    public void ReequippingIsFreeAndTheLineSetsReachWithoutASharkFine()
    {
        Rejected(_api.BuyGearAsync("reinforced"));
        CatchCarp(3);
        Result(_api.BuyGearAsync("reinforced"));
        Result(_api.BuyGearAsync("nylon"));
        Result(_api.BuyGearAsync("reinforced"));
        _api = Open();
        var state = Result(_api.StartRunAsync());
        Assert.That(state.Equipment.Owned, Is.Unique);
        Assert.That(state.Equipment.Get(EquipmentSlots.Line).Id, Is.EqualTo("reinforced"));
        Assert.That(state.ActiveRun.MaxDepth, Is.EqualTo(120f));
        var result = new RunResult { RunId = state.ActiveRun.Id, BittenBy = "f15" };
        Assert.That(Result(_api.CompleteRunAsync(result)).Player.DirtyRubles, Is.EqualTo(30));
    }

    [Test]
    public void BuyingBothAttachmentsPersistsButFuelAndChargeResetForEveryRun()
    {
        CatchCarp(12);
        Result(_api.BuyGearAsync("second-wind"));
        Result(_api.BuyGearAsync("drill"));
        for (var i = 0; i < 2; i++)
        {
            var state = Result(Open().StartRunAsync());
            Assert.That(state.Player.DirtyRubles, Is.Zero);
            var tools = new HookTools(state.Equipment.Get(EquipmentSlots.Drill), state.Equipment.Get(EquipmentSlots.Fan));
            Assert.That(tools.FanReady, Is.True);
            Assert.That(tools.Advance(3f, true), Is.EqualTo(2f));
            Assert.That(tools.Fuel, Is.Zero);
            Assert.That(tools.OnContact(false, false), Is.EqualTo(HookTools.Contact.Zap));
            Assert.That(tools.FanReady, Is.False);
        }
    }

    [Test]
    public void InterruptedRunsCanBeReplacedAndOnlyTheCurrentHaulPaysOut()
    {
        var interrupted = Result(_api.StartRunAsync()).ActiveRun;
        var reopened = Open();
        var current = Result(reopened.StartRunAsync()).ActiveRun;
        Assert.That(current.Id, Is.Not.EqualTo(interrupted.Id));
        Rejected(reopened.CompleteRunAsync(new RunResult { RunId = interrupted.Id, ShotFish = { ["f2"] = 64 } }));
        var paid = Result(reopened.CompleteRunAsync(new RunResult { RunId = current.Id, ShotFish = { ["f2"] = 64 } }));
        Assert.That(paid.Player.RunsCompleted, Is.EqualTo(1));
        Assert.That(paid.Player.DirtyRubles, Is.EqualTo(384));
        Assert.That(Result(Open().LoadProfileAsync()).Player.DirtyRubles, Is.EqualTo(384));
    }

    [Test]
    public void SchoolPreservesPartialMinutesCapsAbsenceAndFundsApartment()
    {
        CatchCarp(72);
        Result(_api.HireTutorAsync("python"));
        Rejected(_api.HireTutorAsync("python"));
        _now = _now.AddSeconds(1799);
        Assert.That(Result(_api.LoadProfileAsync()).Player.LaunderedRubles, Is.EqualTo(58));
        _now = _now.AddSeconds(1);
        Result(_api.AddStudentAsync("python"));
        _now = _now.AddDays(2);
        _api = Open();
        var settled = Result(_api.LoadProfileAsync());
        Assert.That(settled.Player.Reputation, Is.EqualTo(480));
        Assert.That(settled.Player.LaunderedRubles, Is.EqualTo(1440));
        _now = _now.AddMinutes(-1);
        Assert.That(Result(_api.LoadProfileAsync()).Player.Reputation, Is.EqualTo(480));
        _now = _now.AddMinutes(1);
        Rejected(_api.LevelUpHomeAsync("apartment"));
        for (var step = 0; step < 3; step++)
        {
            Result(_api.UpgradeHomeAsync("apartment"));
        }

        var saved = Result(Open().LoadProfileAsync());
        Assert.That(saved.Home["apartment"].Level, Is.EqualTo(1));
        Assert.That(saved.Home["apartment"].Steps, Is.Zero);
        Assert.That(saved.Player.LaunderedRubles, Is.EqualTo(840));
    }

    private IApiClient Open() => new LocalApiClient(new LocalProfileStore(_directory), () => _now);

    private void CatchCarp(int count)
    {
        var run = Result(_api.StartRunAsync()).ActiveRun;
        Result(_api.CompleteRunAsync(new RunResult { RunId = run.Id, ShotFish = { ["f5"] = count } }));
    }

    private static T Result<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private static ApiException Rejected(Task<GameState> task) => Assert.Throws<ApiException>(() => Result(task));
}
#endif
