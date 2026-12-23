using System;
using System.Threading.Tasks;

/// <summary>
/// The player's nickname: checks a new one for the UI and asks the backend to change it.
/// <see cref="Validate"/> repeats the server's rule (GameRules::SetNickname), so keep the two the same.
/// </summary>
public class NicknameService : IDisposable
{
    public const int MinLength = 3;
    public const int MaxLength = 16;

    private readonly IApiClient _api;
    private readonly ProfileSyncService _profile;
    private string _shown;

    public NicknameService(IApiClient api, ProfileSyncService profile)
    {
        _api = api;
        _profile = profile;
        _profile.StateChanged += OnStateChanged;
    }

    /// <summary>Raised when the nickname in the profile changed.</summary>
    public event Action Changed;

    public string Current => _profile.State.Player.Nickname;

    public void Dispose() => _profile.StateChanged -= OnStateChanged;

    /// <summary>Why the server would refuse this nickname, or null if it's fine. Spaces around it don't count.</summary>
    public static string Validate(string nickname)
    {
        var trimmed = (nickname ?? "").Trim(' ');
        if (trimmed.Length < MinLength || trimmed.Length > MaxLength)
        {
            return $"A nickname is {MinLength} to {MaxLength} characters.";
        }

        foreach (var c in trimmed)
        {
            if (!IsAllowed(c))
            {
                return "Only English letters, digits, spaces, _ and - are allowed.";
            }
        }

        if (trimmed.Contains("  "))
        {
            return "No two spaces in a row.";
        }

        return null;
    }

    /// <summary>A valid nickname that differs from the current one.</summary>
    public bool CanChange(string nickname) => Validate(nickname) == null && nickname.Trim(' ') != Current;

    public Task<bool> TryChangeAsync(string nickname) =>
        CanChange(nickname) ? _profile.TryApplyAsync(_api.SetNicknameAsync(nickname.Trim(' '))) : Task.FromResult(false);

    private static bool IsAllowed(char c) =>
        (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == ' ' || c == '_' || c == '-';

    private void OnStateChanged()
    {
        if (Current == _shown)
        {
            return;
        }

        _shown = Current;
        Changed?.Invoke();
    }
}
