#if UNITY_EDITOR
using System.Threading.Tasks;

/// <summary>Provides a convenient replay action for the offline fishing preview.</summary>
public class PreviewFishingResultsFlow : IFishingResultsFlow
{
    private readonly FishingService _fishing;
    private readonly SceneLoader _scenes;
    private readonly PreviewMode _mode;

    public PreviewFishingResultsFlow(FishingService fishing, SceneLoader scenes, PreviewMode mode)
    {
        _fishing = fishing;
        _scenes = scenes;
        _mode = mode;
    }

    public string ContinueLabel => _mode == PreviewMode.Fishing ? "Play again" : "Back to hub";
    public string ResultsNotice => "Offline preview. No rewards saved.";

    public async Task<bool> ContinueAsync()
    {
        if (_mode != PreviewMode.Fishing)
        {
            await _scenes.LoadAsync(SceneNames.Hub);
            return true;
        }

        if (!await _fishing.TryStartRunAsync())
        {
            return false;
        }

        await _scenes.LoadAsync(SceneNames.Fishing);
        return true;
    }
}
#endif
