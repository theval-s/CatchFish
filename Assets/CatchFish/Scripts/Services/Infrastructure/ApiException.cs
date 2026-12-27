using System;

/// <summary>A rejected game action or a failure to load or save the profile.</summary>
public class ApiException : Exception
{
    /// <summary>The server couldn't be reached at all.</summary>
    public const string ConnectionError = "connection_error";

    /// <summary>The server doesn't know this device's guest (see <see cref="IApiClient.SignInAsync"/>).</summary>
    public const string AccountNotFound = "account_not_found";

    /// <summary>This feature is unavailable in the current game configuration.</summary>
    public const string FeatureOff = "feature_off";

    public ApiException(string code, string message)
        : base($"{code}: {message}")
    {
        Code = code;
        Detail = message;
    }

    public string Code { get; }

    /// <summary>Message without the code.</summary>
    public string Detail { get; }
}
