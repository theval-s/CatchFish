using System;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>Runs profile actions locally and returns detached snapshots only after persistence succeeds.</summary>
public sealed class LocalApiClient : IApiClient
{
    private readonly LocalProfileStore _store;
    private readonly Func<DateTime> _utcNow;
#if UNITY_EDITOR
    private readonly Action<GameConfig, GameState> _seedPreview;
#endif
    private GameConfig _config;
    private LocalGameRules _rules;
    private string _snapshot;

    public LocalApiClient(LocalProfileStore store, Func<DateTime> utcNow = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

#if UNITY_EDITOR
    private LocalApiClient(Action<GameConfig, GameState> seedPreview)
    {
        _seedPreview = seedPreview;
        _utcNow = () => DateTime.UtcNow;
    }

    internal static LocalApiClient CreatePreview(Action<GameConfig, GameState> seed) => new LocalApiClient(seed);
#endif

    public bool SupportsAccounts => false;

    public Task SignInAsync() => Task.CompletedTask;
    public Task StartNewPlayerAsync() => Task.FromException(Unsupported());
    public Task<GoogleSignInStart> BeginGoogleSignInAsync(string loginSecret) =>
        Task.FromException<GoogleSignInStart>(Unsupported());
    public Task<GoogleSignInResult> FinishGoogleSignInAsync(string loginId, string loginSecret, bool switchPlayer) =>
        Task.FromException<GoogleSignInResult>(Unsupported());
    public Task<AccountInfo> GetAccountAsync() => Task.FromException<AccountInfo>(Unsupported());
    public Task<DateTime> GetServerTimeAsync() => Task.FromResult(_utcNow());

    public Task<GameConfig> LoadConfigAsync()
    {
        try
        {
            EnsureConfig();
            return Task.FromResult(_config);
        }
        catch (ApiException error)
        {
            return Task.FromException<GameConfig>(error);
        }
    }

    public Task<GameState> LoadProfileAsync() => Apply();
    public Task<GameState> StartRunAsync() => Apply((state, now) => _rules.StartRun(state, now));
    public Task<GameState> CompleteRunAsync(RunResult result) => Apply((state, _) => _rules.CompleteRun(state, result));
    public Task<GameState> BuyGearAsync(string gearId) => Apply((state, _) => _rules.BuyGear(state, gearId));
    public Task<GameState> CompleteQuestAsync(int questId) => Apply((state, _) => _rules.CompleteQuest(state, questId));
    public Task<GameState> HireTutorAsync(string classId) => Apply((state, _) => _rules.HireTutor(state, classId));
    public Task<GameState> AddStudentAsync(string classId) => Apply((state, _) => _rules.AddStudent(state, classId));
    public Task<GameState> UpgradeHomeAsync(string objectId) => Apply((state, _) => _rules.UpgradeHome(state, objectId, true));
    public Task<GameState> LevelUpHomeAsync(string objectId) => Apply((state, _) => _rules.UpgradeHome(state, objectId, false));
    public Task<GameState> SetNicknameAsync(string nickname) => Apply((state, _) => LocalGameRules.SetNickname(state, nickname));
    public Task<GameState> ClaimDailyRewardAsync() => Apply((state, now) => _rules.ClaimDailyReward(state, now));

    private static ApiException Unsupported() => new ApiException(ApiException.FeatureOff, "Accounts are unavailable offline.");

    private void EnsureConfig()
    {
        if (_config != null)
        {
            return;
        }

        var asset = Resources.Load<TextAsset>("LocalGame");
        try
        {
            var config = asset == null ? null : Json.Deserialize<GameConfig>(asset.text);
            if (config?.Fish == null || config.Fish.Count == 0 || config.Quests == null)
            {
                throw new JsonException();
            }

            _rules = new LocalGameRules(config);
            _config = config;
        }
        catch (JsonException)
        {
            throw new ApiException("local_config", "Could not load the bundled game content.");
        }
    }

    // Calls run synchronously on the game thread. Return faults through the task so ProfileSyncService
    // can handle rejected actions, including failures before the first await.
    private Task<GameState> Apply(Action<GameState, DateTime> change = null)
    {
        try
        {
            EnsureConfig();
            var now = _utcNow();
            _snapshot ??= _store?.Load();
            var state = _snapshot == null ? _rules.CreateProfile(now) : Json.Deserialize<GameState>(_snapshot);
#if UNITY_EDITOR
            if (_snapshot == null)
            {
                _seedPreview?.Invoke(_config, state);
            }
#endif

            var refreshed = _rules.Refresh(state, now);
            change?.Invoke(state, now);
            if (_snapshot == null || refreshed || change != null)
            {
                state.SavedAt = now;
                var next = Json.Serialize(state);
                _store?.Save(next);
                _snapshot = next;
            }

            return Task.FromResult(state);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            return Task.FromException<GameState>(new ApiException("save_io",
                "Could not access your local save. Check device storage and retry."));
        }
        catch (Exception error)
        {
            return Task.FromException<GameState>(error);
        }
    }
}
