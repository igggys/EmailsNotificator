using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Application.Abstractions;

/// <summary>Sends an email to the external mail system. Any failure is an exception.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
