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
