namespace Smaoin.Shared.Email;

/// <summary>A single file attached to an <see cref="EmailMessage"/>.</summary>
public sealed record EmailAttachment(string Name, byte[] Bytes, string ContentType = "application/octet-stream");

public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody,
    string? TextBody = null,
    string? ReplyTo = null,
    byte[]? AttachmentBytes = null,
    string? AttachmentName = null,
    string? AttachmentContentType = null,
    IReadOnlyList<EmailAttachment>? Attachments = null)
{
    /// <summary>
    /// For mail a reader signed up for (newsletters, updates): the https address that stops it in one click, without
    /// asking anything more. The SMTP sender adds <c>List-Unsubscribe</c> and <c>List-Unsubscribe-Post:
    /// List-Unsubscribe=One-Click</c> (RFC 8058), so Gmail, Yahoo and Outlook show their own unsubscribe button; they
    /// POST <c>List-Unsubscribe=One-Click</c> to the address, with no cookies and no anti-forgery token, and expect it to
    /// unsubscribe at once. Required by Gmail and Yahoo from bulk senders. Graph cannot set these headers and ignores it.
    /// </summary>
    public Uri? OneClickUnsubscribe { get; init; }

    /// <summary>
    /// For a <c>;</c> list of colleagues who should see who else was told: one message with everybody in To, instead of
    /// the default, a message each with the others hidden. Never for customers. The Graph sender ignores it.
    /// </summary>
    public bool OneMessageToAll { get; init; }

    /// <summary>
    /// Every attachment to send, in order: the <see cref="Attachments"/> list first, then the legacy
    /// single-attachment <see cref="AttachmentBytes"/>/<see cref="AttachmentName"/> trio (kept for
    /// back-compat) if populated. Senders enumerate this so callers can use either shape — or both.
    /// </summary>
    public IEnumerable<EmailAttachment> AllAttachments()
    {
        if (Attachments is not null)
            foreach (var a in Attachments)
                yield return a;

        if (AttachmentBytes is not null && AttachmentName is not null)
            yield return new EmailAttachment(AttachmentName, AttachmentBytes, AttachmentContentType ?? "application/octet-stream");
    }
}
