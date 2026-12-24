#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>In-memory responses for visual testing; never simulates server economy or progression rules.</summary>
internal sealed class OfflinePreviewApi : IApiClient
{
    private readonly PreviewMode _mode;
    private readonly GameState _profile = new GameState();
    private GameConfig _config;

    public OfflinePreviewApi(PreviewMode mode) => _mode = mode;

    public bool SupportsAccounts => false;

    public Task<GameConfig> LoadConfigAsync()
    {
        var configPath = Path.Combine(Application.dataPath, "..", "Server", "content", "game_config.json");
        _config = Json.Deserialize<GameConfig>(File.ReadAllText(configPath));
        _profile.Player.RunsCompleted = 1;
        _profile.Player.Nickname = "Preview";
        _profile.Energy.Amount = _config.Energy.Max;
        _profile.Energy.UpdatedAt = DateTime.UtcNow;
        if (_mode == PreviewMode.Hub)
        {
            _profile.Player.DirtyRubles = 1_000_000;
            _profile.Player.LaunderedRubles = 1_000_000;
            _profile.Player.Gems = 10_000;
            _profile.Player.Reputation = 10_000;
            var apartment = _config.Home.FirstOrDefault(o => o.Id == "apartment");
            if (apartment != null)
            {
                HomeState(apartment.Id).Level = Mathf.Clamp(OfflinePreview.ApartmentLevel, 0, apartment.MaxLevel);
            }

            // Unlock home visuals without replaying the quest graph.
            _profile.Quests.Completed = _config.Quests.Select(q => q.Id).ToList();
        }

        return Task.FromResult(_config);
    }

    public Task<GameState> LoadProfileAsync() => Task.FromResult(_profile);
    public Task<DateTime> GetServerTimeAsync() => Task.FromResult(DateTime.UtcNow);

    public Task<GameState> StartRunAsync()
    {
        _profile.ActiveRun = new ActiveRunState { Id = Guid.NewGuid().ToString("N"), StartedAt = DateTime.UtcNow };
        return LoadProfileAsync();
    }

    public Task<GameState> CompleteRunAsync(RunResult result)
    {
        _profile.ActiveRun = null;
        return LoadProfileAsync();
    }

    public Task SignInAsync() => Task.FromException(Unsupported());
    public Task StartNewPlayerAsync() => Task.FromException(Unsupported());
    public Task<GoogleSignInStart> BeginGoogleSignInAsync(string loginSecret) => Task.FromException<GoogleSignInStart>(Unsupported());
    public Task<GoogleSignInResult> FinishGoogleSignInAsync(string loginId, string loginSecret, bool switchPlayer) =>
        Task.FromException<GoogleSignInResult>(Unsupported());
    public Task<AccountInfo> GetAccountAsync() => Task.FromException<AccountInfo>(Unsupported());
    public Task<GameState> BuyGearAsync(string gearId) => Task.FromException<GameState>(Unsupported());

    // The simple exchange, so the shop can be tried out without a backend.
    public Task<GameState> BuyShopPackAsync(string packId)
    {
        var pack = _config.Shop.FirstOrDefault(p => p.Id == packId);
        if (pack == null || _profile.Player.Gems < pack.Gems)
        {
            return Task.FromException<GameState>(Unsupported());
        }

        _profile.Player.Gems -= pack.Gems;
        foreach (var pair in pack.Rewards)
        {
            _profile.Player.SetResource(pair.Key, _profile.Player.GetResource(pair.Key) + pair.Value);
        }

        return LoadProfileAsync();
    }
    public Task<GameState> CompleteQuestAsync(int questId) => Task.FromException<GameState>(Unsupported());
    public Task<GameState> ClaimDailyRewardAsync() => Task.FromException<GameState>(Unsupported());
    public Task<GameState> RefillEnergyAsync() => Task.FromException<GameState>(Unsupported());

    public Task<GameState> HireTutorAsync(string classId)
    {
        _profile.School.Classes[classId] = new SchoolClassState { HasTutor = true };
        return LoadProfileAsync();
    }

    public Task<GameState> AddStudentAsync(string classId)
    {
        _profile.School.Classes[classId].Students++;
        return LoadProfileAsync();
    }

    public Task<GameState> UpgradeHomeAsync(string objectId, bool useGems)
    {
        HomeState(objectId).Steps++;
        return LoadProfileAsync();
    }

    public Task<GameState> LevelUpHomeAsync(string objectId)
    {
        var state = HomeState(objectId);
        state.Level++;
        state.Steps = 0;
        return LoadProfileAsync();
    }

    // Lets the UI be tried out; the real rules are on the server.
    public Task<GameState> SetNicknameAsync(string nickname)
    {
        _profile.Player.Nickname = nickname.Trim();
        return LoadProfileAsync();
    }

    private HomeObjectState HomeState(string id)
    {
        if (!_profile.Home.TryGetValue(id, out var state))
        {
            state = new HomeObjectState();
            _profile.Home[id] = state;
        }

        return state;
    }

    private static ApiException Unsupported() => new ApiException(
        "offline_preview", "This action requires the real backend. Offline preview does not save progress.");
}
#endif
