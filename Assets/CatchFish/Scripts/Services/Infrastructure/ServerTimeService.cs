using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Backend UTC time (the device clock for local play).
/// Synced at startup and whenever the app comes back to the foreground, advanced in between
/// with the app's own unscaled clock.
/// </summary>
public class ServerTimeService : IDisposable
{
    private readonly IApiClient _api;
    private DateTime _syncedServerTime;
    private double _syncedAtRealtime;
    private bool _synced;

    public ServerTimeService(IApiClient api)
    {
        _api = api;
        Application.focusChanged += OnFocusChanged;
    }

    public DateTime Now => _syncedServerTime.AddSeconds(Time.realtimeSinceStartupAsDouble - _syncedAtRealtime);

    public void Dispose() => Application.focusChanged -= OnFocusChanged;

    public async Task SyncAsync()
    {
        _syncedServerTime = await _api.GetServerTimeAsync();
        _syncedAtRealtime = Time.realtimeSinceStartupAsDouble;
        _synced = true;
    }

    // The app's clock may pause while the phone sleeps. Resync the clock on resume.
    private async void OnFocusChanged(bool hasFocus)
    {
        if (!hasFocus || !_synced)
        {
            return;
        }

        try
        {
            await SyncAsync();
        }
        catch (ApiException e)
        {
            // The last sync keeps counting until the next successful refresh.
            Debug.LogWarning($"Clock sync: {e.Message}");
        }
    }
}
