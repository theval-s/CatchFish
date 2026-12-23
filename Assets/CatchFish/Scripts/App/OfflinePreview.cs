#if UNITY_EDITOR
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VContainer.Unity;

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
            {
                return;
            }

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
            {
                return;
            }

            Debug.LogError("Could not start the offline preview.");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }

        EditorApplication.ExitPlaymode();
    }
}

#endif
