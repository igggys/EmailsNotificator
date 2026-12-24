namespace EmailsNotificator.Domain.Emails;

public interface IEmailMessageRepository
{
    void Add(EmailMessage message);

    Task<EmailMessage?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Guid?> FindIdByIdempotencyKeyAsync(string clientId, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>Identifiers of emails that are due to be sent (including interrupted attempts).</summary>
    Task<IReadOnlyList<Guid>> GetDueIdsAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken);
}
