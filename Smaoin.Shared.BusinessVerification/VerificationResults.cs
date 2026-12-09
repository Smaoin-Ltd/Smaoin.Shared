namespace Smaoin.Shared.BusinessVerification;

/// <summary>The result of matching a supplied identifier against the authoritative registry.</summary>
public enum VerificationOutcome
{
    /// <summary>
    /// The check could not be performed (not configured, registry unreachable, or an error).
    /// Fail-open — treat as "unknown / not yet checked", never as a failure.
    /// </summary>
    Unavailable = 0,

    /// <summary>The registry was reached and holds no record for the supplied number.</summary>
    NotFound = 1,

    /// <summary>A record was found, but its registered name does not match the name supplied.</summary>
    Mismatch = 2,

    /// <summary>A record was found and its registered name matches the name supplied.</summary>
    Verified = 3
}

/// <summary>Outcome of a Companies House company-number check.</summary>
public sealed record CompanyVerificationResult(
    VerificationOutcome Outcome,
    string? RegisteredName = null,
    string? CompanyStatus = null,
    string? CompanyType = null,
    DateOnly? IncorporatedOn = null,
    string? RegisteredAddress = null);

/// <summary>Outcome of an HMRC VAT-number check.</summary>
public sealed record VatVerificationResult(
    VerificationOutcome Outcome,
    string? RegisteredName = null,
    string? RegisteredAddress = null);
