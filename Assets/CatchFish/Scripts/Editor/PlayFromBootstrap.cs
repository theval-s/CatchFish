using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Play mode always starts from the Bootstrap scene, whichever scene is open,
/// so the config and profile are loaded before the hub or fishing scene runs.
/// </summary>
[InitializeOnLoad]
public static class PlayFromBootstrap
{
    private const string BootstrapPath = "Assets/CatchFish/Scenes/Bootstrap.unity";

    static PlayFromBootstrap()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            OfflinePreview.Mode = PreviewMode.None;
            OfflinePreview.ApartmentLevel = 0;
        }

        // Set right before every Play: setting it once at load time could run before the scene asset
        // was imported, and then Play started from the open scene.
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootstrapPath);
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                OfflinePreview.Mode = PreviewMode.None;
                OfflinePreview.ApartmentLevel = 0;
            }
        };
    }

    [MenuItem("CatchFish/Play Fishing Preview (Offline)")]
    private static void PlayFishingPreview()
    {
        OfflinePreview.Mode = PreviewMode.Fishing;
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("CatchFish/Play Hub Preview (Offline)")]
    private static void PlayHubPreview()
    {
        PlayHubApartment(0);
    }

    [MenuItem("CatchFish/Preview Apartment/Renovated")]
    private static void PlayRenovatedPreview() => PlayHubApartment(1);

    [MenuItem("CatchFish/Preview Apartment/Penthouse")]
    private static void PlayPenthousePreview() => PlayHubApartment(2);

    [MenuItem("CatchFish/Preview Apartment/Mansion")]
    private static void PlayMansionPreview() => PlayHubApartment(3);

    private static void PlayHubApartment(int level)
    {
        OfflinePreview.Mode = PreviewMode.Hub;
        OfflinePreview.ApartmentLevel = level;
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("CatchFish/Play Fishing Preview (Offline)", true)]
    [MenuItem("CatchFish/Play Hub Preview (Offline)", true)]
    [MenuItem("CatchFish/Preview Apartment/Renovated", true)]
    [MenuItem("CatchFish/Preview Apartment/Penthouse", true)]
    [MenuItem("CatchFish/Preview Apartment/Mansion", true)]
    private static bool CanPlayFishingPreview() =>
        !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;
}
