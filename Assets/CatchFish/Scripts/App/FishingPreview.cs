#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VContainer.Unity;

/// <summary>Opens the real fishing scene with the repository's config and an in-memory profile.</summary>
public sealed class FishingPreview : IAsyncStartable
{
    private const string SessionKey = "CatchFish.FishingPreview";
    private readonly ConfigService _config;
    private readonly ProfileSyncService _profile;
    private readonly ServerTimeService _time;
    private readonly FishingService _fishing;
    private readonly SceneLoader _scenes;

    public static bool IsActive
    {
        get => SessionState.GetBool(SessionKey, false);
        set => SessionState.SetBool(SessionKey, value);
    }

    public FishingPreview(ConfigService config, ProfileSyncService profile, ServerTimeService time,
        FishingService fishing, SceneLoader scenes)
    {
        _config = config;
        _profile = profile;
        _time = time;
        _fishing = fishing;
        _scenes = scenes;
    }

    public async Awaitable StartAsync(CancellationToken cancellation = default)
    {
        try
        {
            await _config.LoadAsync();
            await _profile.LoadAsync();
            await _time.SyncAsync();
            if (await _fishing.TryStartRunAsync() && !cancellation.IsCancellationRequested)
            {
                await _scenes.LoadAsync(SceneNames.Fishing);
                return;
            }

            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            Debug.LogError("Could not start the offline fishing preview.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }

        EditorApplication.ExitPlaymode();
    }
}

/// <summary>In-memory responses for fishing preview. No credentials or network requests.</summary>
internal sealed class FishingPreviewApi : IApiClient
{
    private readonly GameState _profile = new GameState();

    public Task<GameConfig> LoadConfigAsync()
    {
        var configPath = Path.Combine(Application.dataPath, "..", "Server", "content", "game_config.json");
        var config = Json.Deserialize<GameConfig>(File.ReadAllText(configPath));
        _profile.Player.RunsCompleted = 1;
        _profile.Energy.Amount = config.Energy.Max;
        return Task.FromResult(config);
    }

    public Task<GameState> LoadProfileAsync() => Task.FromResult(_profile);
    public Task<DateTime> GetServerTimeAsync() => Task.FromResult(DateTime.UtcNow);

    public Task<GameState> StartRunAsync()
    {
        _profile.ActiveRun = new ActiveRunState { Id = Guid.NewGuid().ToString("N"), StartedAt = DateTime.UtcNow };
        return Task.FromResult(_profile);
    }

    public Task<GameState> CompleteRunAsync(RunResult result)
    {
        _profile.ActiveRun = null;
        return Task.FromResult(_profile);
    }

    public Task SignInAsync() => throw Unsupported();
    public Task StartNewPlayerAsync() => throw Unsupported();
    public Task<GoogleSignInStart> BeginGoogleSignInAsync(string loginSecret) => throw Unsupported();
    public Task<GoogleSignInResult> FinishGoogleSignInAsync(string loginId, string loginSecret, bool switchPlayer) =>
        throw Unsupported();
    public Task<AccountInfo> GetAccountAsync() => throw Unsupported();
    public Task<GameState> BuyGearAsync(string gearId) => throw Unsupported();
    public Task<GameState> CompleteQuestAsync(int questId) => throw Unsupported();
    public Task<GameState> ClaimDailyRewardAsync() => throw Unsupported();
    public Task<GameState> RefillEnergyAsync() => throw Unsupported();
    public Task<GameState> HireTutorAsync(string classId) => throw Unsupported();
    public Task<GameState> AddStudentAsync(string classId) => throw Unsupported();
    public Task<GameState> UpgradeHomeAsync(string objectId, bool useGems) => throw Unsupported();
    public Task<GameState> LevelUpHomeAsync(string objectId) => throw Unsupported();

    private static NotSupportedException Unsupported() => new NotSupportedException(
        "This action is unavailable in the offline fishing preview.");
}
#endif
