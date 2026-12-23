using System.Threading.Tasks;

/// <summary>Returns a completed fishing run to the hub.</summary>
public class FishingResultsFlow : IFishingResultsFlow
{
    private readonly SceneLoader _scenes;

    public FishingResultsFlow(SceneLoader scenes)
    {
        _scenes = scenes;
    }

    public string ContinueLabel => "Back to hub";
    public string ResultsNotice => "";

    public async Task<bool> ContinueAsync()
    {
        await _scenes.LoadAsync(SceneNames.Hub);
        return true;
    }
}
