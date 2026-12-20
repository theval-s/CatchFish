#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VContainer.Unity;

public enum PreviewMode
{
    None, Fishing, Hub
}

/// <summary>Starts a real scene with local config and an in-memory profile, without signing in.</summary>
public sealed class OfflinePreview : IAsyncStartable
{
    private const string SessionKey = "CatchFish.OfflinePreview";
    private const string ApartmentLevelKey = "CatchFish.OfflinePreview.ApartmentLevel";
    private readonly ConfigService _config;
    private readonly ProfileSyncService _profile;
    private readonly ServerTimeService _time;
    private readonly FishingService _fishing;
    private readonly DailyRewardService _daily;
    private readonly SceneLoader _scenes;

    public static PreviewMode Mode
    {
        get => (PreviewMode)SessionState.GetInt(SessionKey, 0);
        set => SessionState.SetInt(SessionKey, (int)value);
    }

    /// <summary>Starting apartment level for the editor-only Hub preview.</summary>
    public static int ApartmentLevel
    {
        get => SessionState.GetInt(ApartmentLevelKey, 0);
        set => SessionState.SetInt(ApartmentLevelKey, value);
    }

    public OfflinePreview(ConfigService config, ProfileSyncService profile, ServerTimeService time,
        FishingService fishing, DailyRewardService daily, SceneLoader scenes)
    {
        _config = config;
        _profile = profile;
        _time = time;
        _fishing = fishing;
        _daily = daily;
        _scenes = scenes;
    }

    public async Awaitable StartAsync(CancellationToken cancellation = default)
    {
        try
        {
            await _config.LoadAsync();
            await _profile.LoadAsync();
            await _time.SyncAsync();

            if (cancellation.IsCancellationRequested)
                return;

            if (Mode == PreviewMode.Hub)
            {
                // Keep the main screen unobstructed; the reward popup can still be opened manually.
                _daily.TryAnnounce();
                await _scenes.LoadAsync(SceneNames.Hub);
                return;
            }

            if (await _fishing.TryStartRunAsync() && !cancellation.IsCancellationRequested)
            {
                await _scenes.LoadAsync(SceneNames.Fishing);
                return;
            }

            if (cancellation.IsCancellationRequested)
                return;

            Debug.LogError("Could not start the offline preview.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }

        EditorApplication.ExitPlaymode();
    }
}

/// <summary>Local responses for visual testing. Not a backend simulation: changes are discarded on exit.</summary>
internal sealed class OfflinePreviewApi : IApiClient
{
    private readonly PreviewMode _mode;
    private readonly GameState _profile = new GameState();
    private GameConfig _config;

    public OfflinePreviewApi(PreviewMode mode) => _mode = mode;

    public Task<GameConfig> LoadConfigAsync()
    {
        var configPath = Path.Combine(Application.dataPath, "..", "Server", "content", "game_config.json");
        _config = Json.Deserialize<GameConfig>(File.ReadAllText(configPath));
        _profile.Player.RunsCompleted = 1;
        _profile.Energy.Amount = _config.Energy.Max;
        _profile.Energy.UpdatedAt = DateTime.UtcNow;
        if (_mode == PreviewMode.Hub)
        {
            // Ample test resources for every home, school and gear upgrade,
            // including quest requirements. Keep progression gates intact.
            _profile.Player.DirtyRubles = 1_000_000;
            _profile.Player.LaunderedRubles = 1_000_000;
            _profile.Player.Gems = 10_000;
            _profile.Player.Reputation = 10_000;
            var apartment = _config.Home.FirstOrDefault(o => o.Id == "apartment");
            if (apartment != null)
                HomeState(apartment.Id).Level = Mathf.Clamp(OfflinePreview.ApartmentLevel, 0, apartment.MaxLevel);
            _profile.Quests.Active = _config.StartingQuests
                .Concat(_config.Quests.Where(q => q.AutoStart).Select(q => q.Id)).Distinct().ToList();
            foreach (var fish in _config.Fish.Where(f => f.IsCollectible))
                _profile.Player.FishCollection[fish.Id] = 100;
        }
        return Task.FromResult(_config);
    }

    public Task<GameState> LoadProfileAsync() => Task.FromResult(_profile);
    public Task<DateTime> GetServerTimeAsync() => Task.FromResult(DateTime.UtcNow);

    public Task<GameState> StartRunAsync()
    {
        _profile.ActiveRun = new ActiveRunState { Id = Guid.NewGuid().ToString("N"), StartedAt = DateTime.UtcNow };
        // Fishing-only preview always allows another run.
        if (_mode == PreviewMode.Hub)
        {
            _profile.Energy.Amount = Math.Max(0, _profile.Energy.Amount - _config.Energy.RunCost);
            _profile.Energy.UpdatedAt = DateTime.UtcNow;
        }
        return LoadProfileAsync();
    }

    public Task<GameState> CompleteRunAsync(RunResult result)
    {
        _profile.ActiveRun = null;
        return LoadProfileAsync();
    }

    public Task SignInAsync() => Task.FromException(Unsupported());
    public Task StartNewPlayerAsync() => Task.FromException(Unsupported());
    public Task<GoogleSignInStart> BeginGoogleSignInAsync(string loginSecret) =>
        Task.FromException<GoogleSignInStart>(Unsupported());
    public Task<GoogleSignInResult> FinishGoogleSignInAsync(string loginId, string loginSecret, bool switchPlayer) =>
        Task.FromException<GoogleSignInResult>(Unsupported());
    public Task<AccountInfo> GetAccountAsync() => Task.FromResult(new AccountInfo());

    public Task<GameState> BuyGearAsync(string gearId)
    {
        var gear = _config.Gear.First(g => g.Id == gearId);
        _profile.Upgrades.GearLevels.TryGetValue(gearId, out var level);
        Spend(ResourceIds.DirtyRubles, gear.CostAt(level));
        _profile.Upgrades.GearLevels[gearId] = level + 1;
        return LoadProfileAsync();
    }

    public Task<GameState> CompleteQuestAsync(int questId)
    {
        var quest = _config.Quests.First(q => q.Id == questId);
        Spend(quest.Requirements);
        _profile.Quests.Active.Remove(questId);
        _profile.Quests.Completed.Add(questId);
        foreach (var id in quest.UnlocksId)
            if (!_profile.Quests.Active.Contains(id) && !_profile.Quests.Completed.Contains(id))
                _profile.Quests.Active.Add(id);
        return LoadProfileAsync();
    }

    public Task<GameState> ClaimDailyRewardAsync()
    {
        var track = _config.DailyRewards;
        var day = _profile.Daily.NextDay % track.Days.Count;
        foreach (var pair in track.Days[day])
            Spend(pair.Key, -pair.Value);
        _profile.Daily.NextDay = (day + 1) % track.Days.Count;
        _profile.Daily.LastClaimDay = (int)Math.Floor(
            (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays +
            track.UtcOffsetHours / 24.0);
        return LoadProfileAsync();
    }

    public Task<GameState> RefillEnergyAsync()
    {
        Spend(ResourceIds.Gems, _config.Energy.RefillGems);
        _profile.Energy.Amount = _config.Energy.Max;
        _profile.Energy.UpdatedAt = DateTime.UtcNow;
        return LoadProfileAsync();
    }

    public Task<GameState> HireTutorAsync(string classId)
    {
        var data = _config.School.Classes.First(c => c.Id == classId);
        Spend(data.TutorCost);
        _profile.School.Classes[classId] = new SchoolClassState { HasTutor = true };
        return LoadProfileAsync();
    }

    public Task<GameState> AddStudentAsync(string classId)
    {
        var data = _config.School.Classes.First(c => c.Id == classId);
        var state = _profile.School.Classes[classId];
        Spend(data.StudentCostAt(state.Students));
        state.Students++;
        return LoadProfileAsync();
    }

    public Task<GameState> UpgradeHomeAsync(string objectId, bool useGems)
    {
        var data = _config.Home.First(o => o.Id == objectId);
        var state = HomeState(objectId);
        var cost = data.Levels[state.Level].ProgressCost;
        if (useGems)
        {
            var paid = Math.Min(cost, _profile.Player.LaunderedRubles);
            var perGem = Math.Max(1, _config.LrPerGem);
            Spend(ResourceIds.LaunderedRubles, paid);
            Spend(ResourceIds.Gems, (cost - paid + perGem - 1) / perGem);
        }
        else
            Spend(ResourceIds.LaunderedRubles, cost);
        state.Steps++;
        return LoadProfileAsync();
    }

    public Task<GameState> LevelUpHomeAsync(string objectId)
    {
        var state = HomeState(objectId);
        state.Level++;
        state.Steps = 0;
        return LoadProfileAsync();
    }

    private HomeObjectState HomeState(string id)
    {
        if (!_profile.Home.TryGetValue(id, out var state))
            _profile.Home[id] = state = new HomeObjectState();
        return state;
    }

    private void Spend(Dictionary<string, int> cost)
    {
        foreach (var pair in cost)
            Spend(pair.Key, pair.Value);
    }

    private void Spend(string id, int amount) =>
        _profile.Player.SetResource(id, _profile.Player.GetResource(id) - amount);

    private static ApiException Unsupported() => new ApiException(
        "offline_preview", "Account sign-in is unavailable in the offline preview.");
}
#endif
