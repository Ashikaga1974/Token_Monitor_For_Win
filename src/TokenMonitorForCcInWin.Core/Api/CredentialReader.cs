using System.Text.Json;
using TokenMonitorForCcInWin.Core.Configuration;

namespace TokenMonitorForCcInWin.Core.Api;

/// <summary>
/// Reads the OAuth token from the local Claude Code configuration (.credentials.json).
/// Port of read_oauth_token / get_claude_credentials_path from backend/client.py.
/// </summary>
public static class CredentialReader
{
    /// <summary>
    /// Reads the OAuth access token from the claudeAiOauth block of .credentials.json.
    /// </summary>
    /// <exception cref="FileNotFoundException">If the credentials file does not exist.</exception>
    /// <exception cref="InvalidOperationException">If no accessToken is present.</exception>
    public static string ReadOAuthToken()
    {
        string credentialsPath = ClaudePaths.CredentialsPath;
        if (!File.Exists(credentialsPath))
        {
            throw new FileNotFoundException($"Claude-Credentials nicht gefunden unter: {credentialsPath}", credentialsPath);
        }

        using FileStream stream = File.OpenRead(credentialsPath);
        using JsonDocument document = JsonDocument.Parse(stream);

        if (!document.RootElement.TryGetProperty("claudeAiOauth", out JsonElement oauth)
            || !oauth.TryGetProperty("accessToken", out JsonElement token)
            || token.ValueKind != JsonValueKind.String)
        {
            throw new InvalidOperationException("Kein accessToken im claudeAiOauth-Objekt gefunden.");
        }

        string? value = token.GetString();
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException("Kein accessToken im claudeAiOauth-Objekt gefunden.");
        }

        return value;
    }
}
