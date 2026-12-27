using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

/// <summary>Loads bundled content and the device profile before opening the hub.</summary>
public class BootstrapFlow : IAsyncStartable
{
    private readonly ConfigService _config;
    private readonly ProfileSyncService _profile;
    private readonly ServerTimeService _time;
    private readonly SceneLoader _scenes;
    private readonly LoadingScreen _loadingScreen;

    public BootstrapFlow(ConfigService config, ProfileSyncService profile, ServerTimeService time,
        SceneLoader scenes, LoadingScreen loadingScreen)
    {
        _config = config;
        _profile = profile;
        _time = time;
        _scenes = scenes;
        _loadingScreen = loadingScreen;
    }

    public async Awaitable StartAsync(CancellationToken cancellation = default)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await _config.LoadAsync();
                await _profile.LoadAsync();
                await _time.SyncAsync();
                break;
            }
            catch (ApiException e)
            {
                Debug.LogWarning($"Startup: {e.Message}");
                await WaitForRetryAsync(e.Detail, cancellation);
            }
        }

        if (!cancellation.IsCancellationRequested)
        {
            await _scenes.LoadAsync(SceneNames.Hub);
        }
    }

    private async Task WaitForRetryAsync(string message, CancellationToken cancellation)
    {
        var choice = new TaskCompletionSource<bool>();
        void OnRetry() => choice.TrySetResult(true);

        _loadingScreen.RetryClicked += OnRetry;
        _loadingScreen.ShowError(message, false);
        try
        {
            using (cancellation.Register(OnRetry))
            {
                await choice.Task;
            }
        }
        finally
        {
            _loadingScreen.RetryClicked -= OnRetry;
            if (_loadingScreen != null)
            {
                _loadingScreen.HideError();
            }
        }
    }
}
