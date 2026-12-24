using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Application.Emails;

public sealed record EmailDetails(
    Guid Id,
    EmailStatus Status,
    string Subject,
    int MaxRetries,
    int AttemptCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? NextAttemptAt,
    IReadOnlyList<RecipientDetails> Recipients,
    IReadOnlyList<AttachmentDetails> Attachments,
    IReadOnlyList<AttemptDetails> Attempts);

public sealed record RecipientDetails(string Address, RecipientType Type);

public sealed record AttachmentDetails(string FileName, string ContentType, long Size);

public sealed record AttemptDetails(int Number, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string? Error);
