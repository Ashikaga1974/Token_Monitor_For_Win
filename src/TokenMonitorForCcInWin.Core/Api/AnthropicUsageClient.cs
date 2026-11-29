using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using TokenMonitorForCcInWin.Core.Util;

namespace TokenMonitorForCcInWin.Core.Api;

/// <summary>
/// Queries the Anthropic OAuth usage API and handles HTTP 429 backoff.
/// Port of fetch_usage_api from backend/client.py.
/// </summary>
public sealed class AnthropicUsageClient : IUsageClient
{
    private const string ApiUrl = "https://api.anthropic.com/api/oauth/usage";
    private const string ApiBetaHeader = "oauth-2025-04-20";

    private readonly HttpClient _httpClient;
    private readonly RateLimiter _rateLimiter;
    private readonly Func<string> _tokenProvider;

    /// <summary>
    /// Creates the client. The tokenProvider reads the current OAuth token on every request,
    /// so a refreshed token takes effect without recreating the client.
    /// </summary>
    public AnthropicUsageClient(HttpClient httpClient, RateLimiter rateLimiter, Func<string>? tokenProvider = null)
    {
        _httpClient = httpClient;
        _rateLimiter = rateLimiter;
        _tokenProvider = tokenProvider ?? CredentialReader.ReadOAuthToken;
    }

    /// <inheritdoc />
    public bool IsRateLimited => _rateLimiter.IsRateLimited;

    /// <inheritdoc />
    public int RateLimitRemainingSeconds => (int)_rateLimiter.RemainingSeconds;

    /// <inheritdoc />
    public void ResetRateLimit() => _rateLimiter.Reset();

    /// <inheritdoc />
    public async Task<UsageApiResponse> FetchUsageAsync(CancellationToken cancellationToken = default)
    {
        if (_rateLimiter.IsRateLimited)
        {
            throw new RateLimitedException((int)_rateLimiter.RemainingSeconds);
        }

        string token = _tokenProvider();

        using var request = new HttpRequestMessage(HttpMethod.Get, ApiUrl);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("anthropic-beta", ApiBetaHeader);
        request.Headers.UserAgent.ParseAdd("Token Monitor for CC in Win/1.0");

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            int retryAfter = (int)(response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 0);
            _rateLimiter.RegisterRateLimit(retryAfter);
            throw new RateLimitedException((int)_rateLimiter.RemainingSeconds);
        }

        response.EnsureSuccessStatusCode();
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        _rateLimiter.RegisterSuccess();

        return Parse(body);
    }

    /// <summary>
    /// Parses the JSON response body into the response model.
    /// </summary>
    internal static UsageApiResponse Parse(string body)
    {
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;

        return new UsageApiResponse
        {
            FiveHour = ParseLimit(root, "five_hour"),
            SevenDay = ParseLimit(root, "seven_day"),
            SevenDaySonnet = ParseLimit(root, "seven_day_sonnet"),
            RawJson = body,
        };
    }

    /// <summary>
    /// Reads a single limit block (utilization + resets_at) from the root object.
    /// </summary>
    private static UsageLimitDto? ParseLimit(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement block) || block.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        double? utilization = null;
        if (block.TryGetProperty("utilization", out JsonElement util)
            && util.ValueKind == JsonValueKind.Number)
        {
            utilization = util.GetDouble();
        }

        DateTimeOffset? resetsAt = null;
        if (block.TryGetProperty("resets_at", out JsonElement resets))
        {
            resetsAt = resets.ValueKind == JsonValueKind.Number
                ? TimeParsing.ParseFlexible(resets.GetRawText())
                : TimeParsing.ParseFlexible(resets.GetString());
        }

        return new UsageLimitDto(utilization, resetsAt);
    }
}
