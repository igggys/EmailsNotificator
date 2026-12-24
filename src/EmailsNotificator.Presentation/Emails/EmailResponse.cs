using EmailsNotificator.Application.Emails;
using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Presentation.Emails;

/// <summary>Email status and attempt history.</summary>
public sealed record EmailResponse(
    Guid Id,
    EmailStatus Status,
    string Subject,
    int MaxRetries,
    int AttemptCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? NextAttemptAt,
    IReadOnlyList<RecipientResponse> Recipients,
    IReadOnlyList<AttachmentResponse> Attachments,
    IReadOnlyList<AttemptResponse> Attempts)
{
    public static EmailResponse From(EmailDetails email) => new(
        email.Id,
        email.Status,
        email.Subject,
        email.MaxRetries,
        email.AttemptCount,
        email.CreatedAt,
        email.SentAt,
        email.NextAttemptAt,
        [.. email.Recipients.Select(r => new RecipientResponse(r.Address, r.Type))],
        [.. email.Attachments.Select(a => new AttachmentResponse(a.FileName, a.ContentType, a.Size))],
        [.. email.Attempts.Select(a => new AttemptResponse(a.Number, a.StartedAt, a.FinishedAt, a.Error))]);
}

public sealed record RecipientResponse(string Address, RecipientType Type);

public sealed record AttachmentResponse(string FileName, string ContentType, long Size);

public sealed record AttemptResponse(int Number, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string? Error);
