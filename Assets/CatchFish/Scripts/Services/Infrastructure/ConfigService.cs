using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>Loads the game config from the backend and looks things up in it.</summary>
public class ConfigService
{
    private readonly IApiClient _api;
    private readonly Dictionary<string, FishType> _fish = new Dictionary<string, FishType>();
    private readonly Dictionary<int, QuestData> _quests = new Dictionary<int, QuestData>();

    public ConfigService(IApiClient api)
    {
        _api = api;
    }

    public GameConfig Config { get; private set; }

    public bool IsSchoolEnabled => Config?.Features?.School ?? true;

    public bool IsHomeEnabled => Config?.Features?.Home ?? true;

    public bool IsDailyRewardsEnabled => Config?.Features?.DailyRewards ?? false;

    public bool IsShopEnabled => Config?.Features?.Shop ?? true;

    public async Task LoadAsync()
    {
        Config = await _api.LoadConfigAsync();

        _fish.Clear();
        foreach (var fish in Config.Fish)
        {
            _fish[fish.Id] = fish;
        }

        _quests.Clear();
        foreach (var quest in Config.Quests)
        {
            _quests[quest.Id] = quest;
        }
    }

    public FishType GetFish(string id) => _fish.TryGetValue(id, out var fish) ? fish : null;

    public QuestData GetQuest(int id) => _quests.TryGetValue(id, out var quest) ? quest : null;
}
