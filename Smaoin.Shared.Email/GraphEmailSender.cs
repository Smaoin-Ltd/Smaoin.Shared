using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;

namespace Smaoin.Shared.Email;

/// <summary>
/// Sends email via Microsoft Graph (Mail.Send application permission).
/// Use this instead of <see cref="SmtpEmailSender"/> when the mailbox is
/// an Entra ID / Exchange Online mailbox.
/// </summary>
public sealed class GraphEmailSender : IEmailSender
{
    private readonly GraphEmailOptions _options;
    private readonly ILogger<GraphEmailSender> _logger;

    public GraphEmailSender(IOptions<GraphEmailOptions> options, ILogger<GraphEmailSender> logger)
    {
        _options = options.Value;
        _logger  = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var graphClient = BuildClient();

        var msg = new Message
        {
            Subject      = message.Subject,
            Body         = new ItemBody { ContentType = BodyType.Html, Content = message.HtmlBody },
            ToRecipients = [new Recipient { EmailAddress = new EmailAddress { Address = message.To } }],
        };

        if (message.ReplyTo is not null)
        {
            msg.ReplyTo =
            [
                new Recipient { EmailAddress = new EmailAddress { Address = message.ReplyTo } }
            ];
        }

        var attachments = message.AllAttachments()
            .Select(a => (Attachment)new FileAttachment
            {
                Name         = a.Name,
                ContentType  = a.ContentType,
                ContentBytes = a.Bytes,
            })
            .ToList();
        if (attachments.Count > 0)
            msg.Attachments = attachments;

        var requestBody = new SendMailPostRequestBody { Message = msg, SaveToSentItems = false };
        await graphClient.Users[_options.SenderPrincipal].SendMail.PostAsync(requestBody, cancellationToken: cancellationToken);

        _logger.LogInformation("Email sent via Graph to {Recipient} with subject {Subject}", EmailAddressMask.Mask(message.To), message.Subject);
    }

    private GraphServiceClient BuildClient() =>
        new(new ClientSecretCredential(_options.TenantId, _options.ClientId, _options.ClientSecret));
}
