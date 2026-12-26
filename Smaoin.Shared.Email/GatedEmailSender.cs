namespace Smaoin.Shared.Email;

/// <summary>
/// In front of a site's <see cref="IEmailSender"/> everywhere but Production (E-237), put there by <c>AddSmaoinGatedEmail</c>.
/// Each recipient of a <c>;</c> list is judged alone, so an allowed address still gets its copy. A message with nobody left
/// is dropped and counts as sent, so the outbox does not retry it.
/// </summary>
internal sealed class GatedEmailSender(IEmailSender inner, MailGate gate) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var allowed = SmtpEmailSender.SplitRecipients(message.To).Where(gate.Allows).ToArray();
        return allowed.Length == 0
            ? Task.CompletedTask
            : inner.SendAsync(message with { To = string.Join(';', allowed) }, cancellationToken);
    }
}
