using EmailsNotificator.Domain.Emails;
using Microsoft.EntityFrameworkCore;

namespace EmailsNotificator.Infrastructure.Persistence;

internal sealed class EmailMessageRepository(EmailsDbContext context) : IEmailMessageRepository
{
    public void Add(EmailMessage message) => context.EmailMessages.Add(message);

    public Task<EmailMessage?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        context.EmailMessages
            .Include(m => m.Attachments)
            .AsSplitQuery()
            .SingleOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task<Guid?> FindIdByIdempotencyKeyAsync(
        string clientId, string idempotencyKey, CancellationToken cancellationToken) =>
        context.EmailMessages
            .Where(m => m.ClientId == clientId && m.IdempotencyKey == idempotencyKey)
            .Select(m => (Guid?)m.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetDueIdsAsync(
        DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
        await context.EmailMessages
            .Where(m => (m.Status == EmailStatus.Pending || m.Status == EmailStatus.Processing)
                        && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt)
            .Select(m => m.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
}
