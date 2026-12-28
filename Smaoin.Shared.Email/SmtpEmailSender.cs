using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Smaoin.Shared.Email;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        // Send one message per recipient rather than a single message with several To addresses.
        // A clean single-recipient email delivers more reliably (some providers, e.g. Gmail, filter
        // multi-recipient notifications) and keeps recipients private from one another. The one SMTP
        // connection is reused for every recipient. A single-address caller sends exactly one message,
        // unchanged from before.
        using var client = CreateClient(_options);
        await client.ConnectAsync(_options.Host, _options.Port, EncryptionFor(_options), cancellationToken);
        await client.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);

        foreach (var recipient in SplitRecipients(message.To))
        {
            var mime = BuildMimeMessage(_options, message, recipient);
            await client.SendAsync(mime, cancellationToken);
            _logger.LogInformation("Email sent to {Recipient} with subject {Subject}",
                EmailAddressMask.Mask(recipient), message.Subject);
        }

        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    /// <summary>
    /// Builds the MimeKit message for a single recipient <paramref name="to"/> (from, to, subject,
    /// optional reply-to, HTML/text body and every attachment from
    /// <see cref="EmailMessage.AllAttachments"/>).
    /// </summary>
    internal static MimeMessage BuildMimeMessage(EmailOptions options, EmailMessage message, string to)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(options.FromName, options.FromAddress));
        mime.To.Add(MailboxAddress.Parse(to));
        mime.Subject = message.Subject;

        if (message.ReplyTo is not null)
            mime.ReplyTo.Add(MailboxAddress.Parse(message.ReplyTo));

        if (message.OneClickUnsubscribe is { } unsubscribe)
        {
            if (!unsubscribe.IsAbsoluteUri || unsubscribe.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("A one-click unsubscribe address must be an absolute https address (RFC 8058).", nameof(message));
            mime.Headers.Add("List-Unsubscribe", $"<{unsubscribe.AbsoluteUri}>");
            mime.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
        }

        var builder = new BodyBuilder { HtmlBody = message.HtmlBody };
        if (message.TextBody is not null)
            builder.TextBody = message.TextBody;
        foreach (var a in message.AllAttachments())
            builder.Attachments.Add(a.Name, a.Bytes, ContentType.Parse(a.ContentType));
        mime.Body = builder.ToMessageBody();
        return mime;
    }

    /// <summary>
    /// Splits a recipient field into individual addresses. A single address is returned unchanged;
    /// several may be supplied separated by ';' (e.g. an owner mailbox plus an assistant). Semicolon
    /// is used deliberately — it never appears in a valid single RFC 5322 address, so existing
    /// single-address callers are unaffected, including any with a comma inside a quoted display name.
    /// </summary>
    internal static string[] SplitRecipients(string recipients) =>
        recipients.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// The encryption <see cref="EmailOptions.UseSsl"/> asks for. MailKit's own true/false overload is not used: its
    /// <see langword="false"/> means STARTTLS only if offered, and otherwise sends the password unencrypted.
    /// </summary>
    internal static SecureSocketOptions EncryptionFor(EmailOptions options) =>
        options.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

    /// <summary>
    /// Creates the MailKit <see cref="SmtpClient"/>. When
    /// <see cref="EmailOptions.AcceptAllServerCertificates"/> is set, installs an accept-all TLS
    /// certificate callback before connecting (see the warning on that option). The caller owns the
    /// returned client and must dispose it.
    /// </summary>
    internal static SmtpClient CreateClient(EmailOptions options)
    {
        var client = new SmtpClient();
        if (options.AcceptAllServerCertificates)
            client.ServerCertificateValidationCallback = (_, _, _, _) => true;
        return client;
    }
}
