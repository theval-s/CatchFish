using System;
using VContainer.Unity;

/// <summary>Starts fishing runs from the hub and shows the "!" on the Quests tab.</summary>
public class HubMenuPresenter : IStartable, IDisposable
{
    private readonly HubMenuView _view;
    private readonly FishingService _fishing;
    private readonly QuestService _quests;
    private readonly ConfigService _config;
    private readonly SceneLoader _scenes;
    private bool _starting;

    public HubMenuPresenter(HubMenuView view, FishingService fishing, QuestService quests,
        ConfigService config, SceneLoader scenes)
    {
        _view = view;
        _fishing = fishing;
        _quests = quests;
        _config = config;
        _scenes = scenes;
    }

    public void Start()
    {
        _view.SetSchoolVisible(_config.IsSchoolEnabled);
        _view.SetFirstRunMode(_fishing.IsFirstRun);
        _view.GoFishingClicked += OnGoFishing;
        _view.TackleClicked += OnTackle;
        _quests.Changed += RefreshBadge;
        RefreshBadge();
    }

    public void Dispose()
    {
        _view.GoFishingClicked -= OnGoFishing;
        _view.TackleClicked -= OnTackle;
        _quests.Changed -= RefreshBadge;
    }

    // Clicks are ignored while the backend starts the run; after that the loading screen blocks input.
    private async void OnGoFishing()
    {
        if (_starting)
        {
            return;
        }

        _starting = true;
        var started = await _fishing.TryStartRunAsync();
        if (started)
        {
            await _scenes.LoadAsync(SceneNames.Fishing);
        }
        _starting = false;
    }

    private void OnTackle()
    {
        if (!_fishing.IsFirstRun)
        {
            _view.ShowTackle();
        }
    }

    private void RefreshBadge() => _view.SetQuestsBadge(_quests.HasCompletable);
}
