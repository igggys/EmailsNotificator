using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Options;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Application.Emails;

/// <summary>Accepts an email into the queue. The actual sending is done by a background process.</summary>
public sealed class QueueEmailHandler(
    IEmailMessageRepository repository,
    IUnitOfWork unitOfWork,
    IOptions<EmailDeliveryOptions> options,
    TimeProvider timeProvider)
{
    public async Task<Guid> HandleAsync(QueueEmailCommand command, CancellationToken cancellationToken)
    {
        var message = EmailMessage.Create(
            command.ClientId,
            command.Subject,
            command.Body,
            command.IsHtml,
            [
                .. ToRecipients(command.To, RecipientType.To),
                .. ToRecipients(command.Cc, RecipientType.Cc),
                .. ToRecipients(command.Bcc, RecipientType.Bcc)
            ],
            [.. command.Attachments.Select(a => EmailAttachment.Create(a.FileName, a.ContentType, a.Content))],
            command.MaxRetries ?? options.Value.DefaultMaxRetries,
            timeProvider.GetUtcNow(),
            command.IdempotencyKey);

        if (await FindExistingAsync(command, cancellationToken) is { } existingId)
            return existingId;

        repository.Add(message);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return message.Id;
        }
        catch (UniqueConflictException)
        {
            // A concurrent request with the same key was saved first.
            if (await FindExistingAsync(command, cancellationToken) is { } winnerId)
                return winnerId;

            throw;
        }
    }

    private async Task<Guid?> FindExistingAsync(QueueEmailCommand command, CancellationToken cancellationToken) =>
        command.IdempotencyKey is { } key
            ? await repository.FindIdByIdempotencyKeyAsync(command.ClientId, key, cancellationToken)
            : null;

    private static IEnumerable<EmailRecipient> ToRecipients(IEnumerable<string> addresses, RecipientType type) =>
        addresses.Select(address => new EmailRecipient(EmailAddress.Create(address), type));
}
