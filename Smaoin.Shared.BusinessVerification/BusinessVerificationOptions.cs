using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.BusinessVerification;

/// <summary>
/// Configuration for <see cref="IBusinessVerificationService"/>. Bind from the
/// <c>"BusinessVerification"</c> section. Each verifier is independent: if its credential is
/// absent the verifier returns <see cref="VerificationOutcome.Unavailable"/> rather than throwing,
/// so a site can enable Companies House, VAT, both, or neither without any code change.
/// </summary>
public sealed class BusinessVerificationOptions
{
    public const string SectionName = "BusinessVerification";

    /// <summary>
    /// Companies House Public Data API key (free — register at developer.company-information.service.gov.uk).
    /// Sent as HTTP Basic: the key is the username, the password is blank. Leave null to disable company checks.
    /// </summary>
    public string? CompaniesHouseApiKey { get; set; }

    /// <summary>Companies House API base URL. Override only for tests.</summary>
    public string CompaniesHouseBaseUrl { get; set; } = "https://api.company-information.service.gov.uk/";

    /// <summary>
    /// HMRC application (client-credentials) client id for the "Check a UK VAT Number" API v2.0.
    /// Leave null (with the secret) to disable VAT checks.
    /// </summary>
    public string? HmrcClientId { get; set; }

    /// <summary>HMRC application client secret.</summary>
    public string? HmrcClientSecret { get; set; }

    /// <summary>HMRC API base URL. Production by default; the sandbox is https://test-api.service.hmrc.gov.uk/.</summary>
    public string HmrcBaseUrl { get; set; } = "https://api.service.hmrc.gov.uk/";

    /// <summary>Per-request timeout, in seconds, for each external call.</summary>
    [Range(1, 120)]
    public int TimeoutSeconds { get; set; } = 8;
}
