namespace Smaoin.Shared.BusinessVerification;

/// <summary>
/// Verifies UK business identifiers against authoritative registries (Companies House and HMRC VAT).
/// Both methods are best-effort and fail-open: on any error or missing configuration they return
/// <see cref="VerificationOutcome.Unavailable"/> rather than throwing (cancellation excepted), so a
/// caller can run them inline without a try/catch and re-run later.
/// </summary>
public interface IBusinessVerificationService
{
    /// <summary>
    /// Looks up a Companies House company number and reports whether the registered name matches
    /// <paramref name="expectedName"/>.
    /// </summary>
    Task<CompanyVerificationResult> VerifyCompanyAsync(
        string companyNumber, string expectedName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up a UK VAT number via HMRC and reports whether the registered name matches
    /// <paramref name="expectedName"/>.
    /// </summary>
    Task<VatVerificationResult> VerifyVatAsync(
        string vatNumber, string expectedName, CancellationToken cancellationToken = default);
}
