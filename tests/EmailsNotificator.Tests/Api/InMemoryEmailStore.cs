using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Application.Emails;
using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Tests.Api;

/// <summary>Replaces the database.</summary>
internal sealed class InMemoryEmailStore : IEmailMessageRepository, IUnitOfWork, IEmailQueries
{
    private readonly List<EmailMessage> _messages = [];

    public Exception? SaveError { get; set; }

    public int Count => _messages.Count;

    public EmailMessage Get(Guid id) => _messages.Single(m => m.Id == id);

    public void Add(EmailMessage message) => _messages.Add(message);

    public Task<EmailMessage?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_messages.SingleOrDefault(m => m.Id == id));

    public Task<Guid?> FindIdByIdempotencyKeyAsync(string clientId, string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(_messages.SingleOrDefault(m => m.ClientId == clientId && m.IdempotencyKey == idempotencyKey)?.Id);

    public Task<IReadOnlyList<Guid>> GetDueIdsAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        SaveError is null ? Task.CompletedTask : Task.FromException(SaveError);

    public Task<EmailDetails?> GetAsync(Guid id, string clientId, CancellationToken cancellationToken) =>
        Task.FromResult(_messages
            .Where(m => m.Id == id && m.ClientId == clientId)
            .Select(m => new EmailDetails(
                m.Id, m.Status, m.Subject, m.MaxRetries, m.AttemptCount, m.CreatedAt, m.SentAt, m.NextAttemptAt,
                [.. m.Recipients.Select(r => new RecipientDetails(r.Address.Value, r.Type))],
                [.. m.Attachments.Select(a => new AttachmentDetails(a.FileName, a.ContentType, a.Content.Length))],
                [.. m.Attempts.Select(a => new AttemptDetails(a.Number, a.StartedAt, a.FinishedAt, a.Error))]))
            .SingleOrDefault());
}
