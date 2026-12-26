using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Email;

/// <summary>
/// Who a non-production site may email, config section <c>MailGate</c>. Empty (the default) means nobody.
/// </summary>
public sealed class MailGateOptions
{
    public const string SectionName = "MailGate";

    /// <summary>Whole addresses, e.g. <c>hello@example.co.uk</c>. There are no wildcards and no whole domains.</summary>
    public List<string> AllowedRecipients { get; set; } = [];
}

/// <summary>
/// Stops a non-production site sending real mail to anyone but its allow-list. Most sites' tst shares prod's mail account
/// and its daily limit, so a scan or a test that posts a form there spends what real customers need (E-237).
/// Registered by <c>AddSmaoinMailGate</c>, which does nothing in Production. A site's sender asks
/// <see cref="Allows"/> before each send, and treats a refusal as sent, so nothing retries it.
/// </summary>
public sealed class MailGate(IOptions<MailGateOptions> options, ILogger<MailGate> logger)
{
    private readonly HashSet<string> _allowed = new(
        options.Value.AllowedRecipients.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// May this be sent? True only when <paramref name="to"/> is exactly one allowed address: a list of recipients or a
    /// display name is refused. A refusal is logged with the address masked and without the subject, which can name people.
    /// </summary>
    public bool Allows(string? to)
    {
        if (!string.IsNullOrWhiteSpace(to) && _allowed.Contains(to.Trim())) return true;
        logger.LogInformation("Mail gate: not sent to {Recipient}, who is not in MailGate:AllowedRecipients.", EmailAddressMask.Mask(to));
        return false;
    }
}
