using Microsoft.Extensions.Logging;

namespace Smaoin.Shared.BusinessVerification;

/// <inheritdoc cref="IBusinessVerificationService"/>
internal sealed class BusinessVerificationService : IBusinessVerificationService
{
    private readonly ICompaniesHouseClient _companiesHouse;
    private readonly IHmrcVatClient _vat;
    private readonly ILogger<BusinessVerificationService> _log;

    public BusinessVerificationService(
        ICompaniesHouseClient companiesHouse,
        IHmrcVatClient vat,
        ILogger<BusinessVerificationService> log)
    {
        _companiesHouse = companiesHouse;
        _vat = vat;
        _log = log;
    }

    public async Task<CompanyVerificationResult> VerifyCompanyAsync(
        string companyNumber, string expectedName, CancellationToken cancellationToken = default)
    {
        CompanyRecord? record;
        try
        {
            record = await _companiesHouse.LookupAsync(companyNumber, cancellationToken);
        }
        // Fail-open external boundary — an outage must never fail the caller; the caller cancelling is let through
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _log.LogWarning(ex, "Companies House verification failed; returning Unavailable.");
            return new CompanyVerificationResult(VerificationOutcome.Unavailable);
        }

        if (record is null) return new CompanyVerificationResult(VerificationOutcome.Unavailable);
        if (!record.Found) return new CompanyVerificationResult(VerificationOutcome.NotFound);

        var outcome = BusinessNameMatcher.IsMatch(expectedName, record.Name)
            ? VerificationOutcome.Verified
            : VerificationOutcome.Mismatch;

        return new CompanyVerificationResult(
            outcome, record.Name, record.Status, record.Type, record.IncorporatedOn, record.Address);
    }

    public async Task<VatVerificationResult> VerifyVatAsync(
        string vatNumber, string expectedName, CancellationToken cancellationToken = default)
    {
        VatRecord? record;
        try
        {
            record = await _vat.LookupAsync(vatNumber, cancellationToken);
        }
        // Fail-open external boundary; the caller cancelling is let through
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _log.LogWarning(ex, "VAT verification failed; returning Unavailable.");
            return new VatVerificationResult(VerificationOutcome.Unavailable);
        }

        if (record is null) return new VatVerificationResult(VerificationOutcome.Unavailable);
        if (!record.Found) return new VatVerificationResult(VerificationOutcome.NotFound);

        var outcome = BusinessNameMatcher.IsMatch(expectedName, record.Name)
            ? VerificationOutcome.Verified
            : VerificationOutcome.Mismatch;

        return new VatVerificationResult(outcome, record.Name, record.Address);
    }
}
