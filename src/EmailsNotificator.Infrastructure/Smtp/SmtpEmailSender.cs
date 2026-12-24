using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Options;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EmailsNotificator.Infrastructure.Smtp;

public sealed class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var mimeMessage = ToMimeMessage(message, settings);
        using var client = new SmtpClient();

        await client.ConnectAsync(settings.Host, settings.Port, settings.Security.ToMailKit(), cancellationToken);

        if (!string.IsNullOrEmpty(settings.Username))
        {
            // LOGIN sends the same data as PLAIN. If both are tried, Gmail closes the connection after
            // the first rejection, and "server has disconnected" hides the actual reason (535).
            if (client.AuthenticationMechanisms.Contains("PLAIN"))
                client.AuthenticationMechanisms.Remove("LOGIN");

            await client.AuthenticateAsync(settings.Username, settings.Password ?? "", cancellationToken);
        }

        // If the server rejects at least one recipient, SmtpSendRequest throws an exception
        // and nobody receives the email: a retry will not create duplicates for the others.
        await client.SendAsync(new SmtpSendRequest(mimeMessage), cancellationToken);

        // The email has already been accepted: an error while disconnecting must not cause it to be sent again.
        try
        {
            await client.DisconnectAsync(quit: true, cancellationToken);
        }
        catch (Exception)
        {
            // Dispose will close the connection.
        }
    }

    private static MimeMessage ToMimeMessage(EmailMessage message, SmtpOptions settings)
    {
        var fromDomain = settings.FromAddress[(settings.FromAddress.LastIndexOf('@') + 1)..];
        var mimeMessage = new MimeMessage
        {
            Subject = message.Subject,
            Date = message.CreatedAt,
            // The same for all attempts so that mail systems can recognize a duplicate.
            MessageId = $"{message.Id:N}@{fromDomain}"
        };

        mimeMessage.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));

        foreach (var recipient in message.Recipients)
        {
            var list = recipient.Type switch
            {
                RecipientType.To => mimeMessage.To,
                RecipientType.Cc => mimeMessage.Cc,
                RecipientType.Bcc => mimeMessage.Bcc,
                _ => throw new InvalidOperationException($"Unknown recipient type: {recipient.Type}.")
            };
            list.Add(new MailboxAddress(null, recipient.Address.Value));
        }

        var body = new BodyBuilder();
        if (message.IsHtml)
            body.HtmlBody = message.Body;
        else
            body.TextBody = message.Body;

        foreach (var attachment in message.Attachments)
        {
            var contentType = ContentType.TryParse(attachment.ContentType, out var parsed)
                ? parsed
                : ContentType.Parse(EmailAttachment.DefaultContentType);
            body.Attachments.Add(attachment.FileName, attachment.Content, contentType);
        }

        mimeMessage.Body = body.ToMessageBody();
        return mimeMessage;
    }
}
