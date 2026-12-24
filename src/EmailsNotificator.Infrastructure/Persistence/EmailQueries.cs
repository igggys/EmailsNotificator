using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Application.Emails;
using EmailsNotificator.Domain.Emails;
using Microsoft.EntityFrameworkCore;

namespace EmailsNotificator.Infrastructure.Persistence;

internal sealed class EmailQueries(EmailsDbContext context) : IEmailQueries
{
    public Task<EmailDetails?> GetAsync(Guid id, string clientId, CancellationToken cancellationToken) =>
        context.EmailMessages
            .AsNoTracking()
            .AsSplitQuery()
            .Where(m => m.Id == id && m.ClientId == clientId)
            .Select(m => new EmailDetails(
                m.Id,
                m.Status,
                m.Subject,
                m.MaxRetries,
                m.AttemptCount,
                m.CreatedAt,
                m.SentAt,
                // For Processing this is the internal lease deadline, not the time of the next attempt.
                m.Status == EmailStatus.Pending ? m.NextAttemptAt : null,
                m.Recipients.Select(r => new RecipientDetails(r.Address.Value, r.Type)).ToList(),
                m.Attachments.Select(a => new AttachmentDetails(a.FileName, a.ContentType, a.Content.Length)).ToList(),
                m.Attempts.OrderBy(a => a.Number)
                    .Select(a => new AttemptDetails(a.Number, a.StartedAt, a.FinishedAt, a.Error)).ToList()))
            .SingleOrDefaultAsync(cancellationToken);
}
