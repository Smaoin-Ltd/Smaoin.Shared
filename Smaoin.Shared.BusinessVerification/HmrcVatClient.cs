using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.BusinessVerification;

internal interface IHmrcVatClient
{
    /// <summary>
    /// Returns <c>null</c> when the check could not be performed (unconfigured, no token, or an HTTP error),
    /// <see cref="VatRecord.Absent"/> when HMRC has no such VAT number, otherwise the registered record.
    /// </summary>
    Task<VatRecord?> LookupAsync(string vatNumber, CancellationToken cancellationToken);
}

internal sealed record VatRecord(bool Found, string? Name = null, string? Address = null)
{
    public static readonly VatRecord Absent = new(false);
}

/// <summary>
/// HMRC "Check a UK VAT Number" API v2.0 client. The endpoint is application-restricted, so this
/// obtains an OAuth2 client-credentials token (scope <c>read:vat</c>) and caches it until shortly
/// before expiry. Registered as a singleton so the cached token is shared across requests.
/// </summary>
internal sealed class HmrcVatClient : IHmrcVatClient
{
    private const string AcceptVersion = "application/vnd.hmrc.2.0+json";

    private readonly HttpClient _http;
    private readonly BusinessVerificationOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<HmrcVatClient> _log;

    private readonly SemaphoreSlim _tokenGate = new(1, 1);
    private string? _token;
    private DateTimeOffset _tokenExpiresAt;

    public HmrcVatClient(
        IHttpClientFactory factory,
        IOptions<BusinessVerificationOptions> options,
        TimeProvider clock,
        ILogger<HmrcVatClient> log)
    {
        _options = options.Value;
        _http = factory.CreateClient(BusinessVerificationHttpClients.HmrcVat);
        _http.BaseAddress ??= new Uri(_options.HmrcBaseUrl);
        _clock = clock;
        _log = log;
    }

    public async Task<VatRecord?> LookupAsync(string vatNumber, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.HmrcClientId) || string.IsNullOrWhiteSpace(_options.HmrcClientSecret))
            return null;

        var vrn = new string((vatNumber ?? string.Empty).Where(char.IsDigit).ToArray());
        if (vrn.Length is < 9 or > 12) return VatRecord.Absent; // not a plausible VAT registration number

        var token = await GetTokenAsync(cancellationToken);
        if (token is null) return null;

        using var request = new HttpRequestMessage(HttpMethod.Get, $"organisations/vat/check-vat-number/lookup/{vrn}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.ParseAdd(AcceptVersion);

        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest) return VatRecord.Absent;
        if (!response.IsSuccessStatusCode)
        {
            _log.LogWarning("HMRC VAT check returned {Status}.", (int)response.StatusCode);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("target", out var target) || target.ValueKind != JsonValueKind.Object)
            return null;

        return new VatRecord(
            Found: true,
            Name: RegistryJson.GetString(target, "name"),
            Address: target.TryGetProperty("address", out var address) && address.ValueKind == JsonValueKind.Object
                ? RegistryJson.JoinAddress(address, "line1", "line2", "line3", "line4", "postcode", "countryCode")
                : null);
    }

    private async Task<string?> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && _clock.GetUtcNow() < _tokenExpiresAt) return _token;

        await _tokenGate.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && _clock.GetUtcNow() < _tokenExpiresAt) return _token;

            using var request = new HttpRequestMessage(HttpMethod.Post, "oauth/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = _options.HmrcClientId!,
                    ["client_secret"] = _options.HmrcClientSecret!,
                    ["scope"] = "read:vat"
                })
            };

            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _log.LogWarning("HMRC token request returned {Status}.", (int)response.StatusCode);
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            var accessToken = root.TryGetProperty("access_token", out var tokenElement) ? tokenElement.GetString() : null;
            if (string.IsNullOrEmpty(accessToken)) return null;

            var expiresIn = root.TryGetProperty("expires_in", out var expiry) && expiry.TryGetInt32(out var seconds) ? seconds : 14400;
            _token = accessToken;
            _tokenExpiresAt = _clock.GetUtcNow().AddSeconds(Math.Max(30, expiresIn - 60)); // refresh a minute early
            return _token;
        }
        finally
        {
            _tokenGate.Release();
        }
    }
}
