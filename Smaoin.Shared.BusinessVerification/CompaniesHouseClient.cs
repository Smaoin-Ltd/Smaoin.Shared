using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.BusinessVerification;

internal interface ICompaniesHouseClient
{
    /// <summary>
    /// Returns <c>null</c> when the check could not be performed (unconfigured or an HTTP error),
    /// <see cref="CompanyRecord.Absent"/> when the registry has no such company, otherwise the company data.
    /// </summary>
    Task<CompanyRecord?> LookupAsync(string companyNumber, CancellationToken cancellationToken);
}

internal sealed record CompanyRecord(
    bool Found,
    string? Name = null,
    string? Status = null,
    string? Type = null,
    DateOnly? IncorporatedOn = null,
    string? Address = null)
{
    public static readonly CompanyRecord Absent = new(false);
}

internal sealed class CompaniesHouseClient : ICompaniesHouseClient
{
    private readonly HttpClient _http;
    private readonly string? _apiKey;
    private readonly ILogger<CompaniesHouseClient> _log;

    public CompaniesHouseClient(
        IHttpClientFactory factory,
        IOptions<BusinessVerificationOptions> options,
        ILogger<CompaniesHouseClient> log)
    {
        var value = options.Value;
        _http = factory.CreateClient(BusinessVerificationHttpClients.CompaniesHouse);
        _http.BaseAddress ??= new Uri(value.CompaniesHouseBaseUrl);
        _apiKey = value.CompaniesHouseApiKey;
        _log = log;
    }

    public async Task<CompanyRecord?> LookupAsync(string companyNumber, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiKey)) return null;

        var number = new string((companyNumber ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (number.Length is < 6 or > 10) return CompanyRecord.Absent; // not a plausible company number

        using var request = new HttpRequestMessage(HttpMethod.Get, $"company/{number}");
        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes(_apiKey + ":"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return CompanyRecord.Absent;
        if (!response.IsSuccessStatusCode)
        {
            _log.LogWarning("Companies House returned {Status} for company {Number}.", (int)response.StatusCode, number);
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        return new CompanyRecord(
            Found: true,
            Name: RegistryJson.GetString(root, "company_name"),
            Status: RegistryJson.GetString(root, "company_status"),
            Type: RegistryJson.GetString(root, "type"),
            IncorporatedOn: DateOnly.TryParse(RegistryJson.GetString(root, "date_of_creation"), out var date) ? date : null,
            Address: root.TryGetProperty("registered_office_address", out var address) && address.ValueKind == JsonValueKind.Object
                ? RegistryJson.JoinAddress(address, "address_line_1", "address_line_2", "locality", "region", "postal_code", "country")
                : null);
    }
}
