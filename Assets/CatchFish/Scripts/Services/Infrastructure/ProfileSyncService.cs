using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Publishes committed profile snapshots. Domain services pass each <see cref="IApiClient"/>
/// action through <see cref="TryApplyAsync"/> so a failed save leaves the displayed state intact.
/// </summary>
public class ProfileSyncService
{
    private readonly IApiClient _api;

    public ProfileSyncService(IApiClient api)
    {
        _api = api;
    }

    /// <summary>Raised when the backend sent a new profile.</summary>
    public event Action StateChanged;

    public GameState State { get; private set; }

    public async Task LoadAsync()
    {
        State = await _api.LoadProfileAsync();
    }

    /// <summary>Refreshes changes the backend makes over time (the school).</summary>
    public Task<bool> TryRefreshAsync() => TryApplyAsync(_api.LoadProfileAsync());

    /// <summary>
    /// Waits for a backend action and takes the profile it returns. False if the backend refused
    /// the action or couldn't be reached; the state then stays as it was.
    /// </summary>
    public async Task<bool> TryApplyAsync(Task<GameState> request)
    {
        try
        {
            State = await request;
        }
        catch (ApiException e) when (e.Code == ApiException.FeatureOff)
        {
            Debug.LogWarning($"Feature disabled: {e.Detail}");
            return false;
        }
        catch (ApiException e)
        {
            Debug.LogWarning($"Backend: {e.Message}");
            return false;
        }
        catch (Exception e)
        {
            // Callers fire and forget, so a bug here would otherwise go unnoticed.
            Debug.LogException(e);
            return false;
        }

        StateChanged?.Invoke();
        return true;
    }
}
