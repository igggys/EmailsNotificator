using EmailsNotificator.Domain.Common;

namespace EmailsNotificator.Domain.Emails;

/// <summary>Aggregate root: an email and its entire delivery lifecycle.</summary>
public sealed class EmailMessage
{
    public const int MaxSubjectLength = 500;
    public const int MaxClientIdLength = 100;
    public const int MaxIdempotencyKeyLength = 100;
    public const int MaxRecipients = 100;
    public const int MaxAttachments = 20;
    public const int MaxAttachmentsTotalBytes = 20 * 1024 * 1024;
    public const int MaxAllowedRetries = 20;

    private readonly List<EmailRecipient> _recipients = [];
    private readonly List<EmailAttachment> _attachments = [];
    private readonly List<DeliveryAttempt> _attempts = [];

    public Guid Id { get; private set; }

    /// <summary>The service on whose behalf the email was created.</summary>
    public string ClientId { get; private set; } = null!;

    public string? IdempotencyKey { get; private set; }
    public string Subject { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public bool IsHtml { get; private set; }

    /// <summary>Number of retries after the first failed attempt. Total attempts: MaxRetries + 1.</summary>
    public int MaxRetries { get; private set; }

    public EmailStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>
    /// When the email can be picked up again. For Pending this is the time to send it,
    /// for Processing it is the moment after which an interrupted attempt is considered lost.
    /// </summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    public IReadOnlyList<EmailRecipient> Recipients => _recipients;
    public IReadOnlyList<EmailAttachment> Attachments => _attachments;
    public IReadOnlyList<DeliveryAttempt> Attempts => _attempts;

    private EmailMessage()
    {
    }

    public static EmailMessage Create(
        string clientId,
        string? subject,
        string? body,
        bool isHtml,
        IReadOnlyCollection<EmailRecipient> recipients,
        IReadOnlyCollection<EmailAttachment> attachments,
        int maxRetries,
        DateTimeOffset now,
        string? idempotencyKey = null)
    {
        if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > MaxClientIdLength)
            throw new DomainException("The sending service is not specified.");

        if (string.IsNullOrWhiteSpace(subject) || subject.Length > MaxSubjectLength)
            throw new DomainException($"The subject is required and must not exceed {MaxSubjectLength} characters.");

        if (subject.Any(char.IsControl))
            throw new DomainException("The subject must not contain line breaks or control characters.");

        if (string.IsNullOrWhiteSpace(body))
            throw new DomainException("The message text is required.");

        if (maxRetries is < 0 or > MaxAllowedRetries)
            throw new DomainException($"The number of retries must be between 0 and {MaxAllowedRetries}.");

        if (idempotencyKey is not null
            && (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > MaxIdempotencyKeyLength))
            throw new DomainException($"The idempotency key must contain 1 to {MaxIdempotencyKeyLength} characters.");

        if (attachments.Count > MaxAttachments)
            throw new DomainException($"There can be no more than {MaxAttachments} attachments.");

        if (attachments.Sum(a => (long)a.Content.Length) > MaxAttachmentsTotalBytes)
            throw new DomainException($"The total size of attachments must not exceed {MaxAttachmentsTotalBytes / 1024 / 1024} MB.");

        var message = new EmailMessage
        {
            Id = Guid.CreateVersion7(now),
            ClientId = clientId,
            IdempotencyKey = idempotencyKey,
            Subject = subject,
            Body = body,
            IsHtml = isHtml,
            MaxRetries = maxRetries,
            Status = EmailStatus.Pending,
            CreatedAt = now,
            NextAttemptAt = now
        };

        // The same address must not receive the email twice; on duplicates To takes priority, then Cc, then Bcc.
        message._recipients.AddRange(
            recipients.OrderBy(r => r.Type).DistinctBy(r => r.Address.Value, StringComparer.OrdinalIgnoreCase));

        if (message._recipients.All(r => r.Type != RecipientType.To))
            throw new DomainException("At least one recipient is required in the To field.");

        if (message._recipients.Count > MaxRecipients)
            throw new DomainException($"There can be no more than {MaxRecipients} recipients.");

        message._attachments.AddRange(attachments);
        return message;
    }

    /// <summary>
    /// Starts a new attempt. Returns false if sending is not allowed: the email is not due yet,
    /// it is already finished, or the interrupted attempt was the last one.
    /// </summary>
    /// <param name="now">Current time.</param>
    /// <param name="lease">How long an attempt may last before it is considered interrupted.</param>
    public bool TryBeginAttempt(DateTimeOffset now, TimeSpan lease)
    {
        if (Status is not (EmailStatus.Pending or EmailStatus.Processing) || NextAttemptAt > now)
            return false;

        // The process crashed while sending: such an attempt also counts towards the limit.
        if (Status == EmailStatus.Processing)
        {
            CurrentAttempt.Finish(now, "The attempt was interrupted: the service stopped before it finished.");

            if (RetriesExhausted)
            {
                GiveUp();
                return false;
            }
        }

        AttemptCount++;
        _attempts.Add(new DeliveryAttempt(AttemptCount, now));
        Status = EmailStatus.Processing;
        NextAttemptAt = now + lease;
        return true;
    }

    public void MarkSent(DateTimeOffset now)
    {
        EnsureProcessing();

        CurrentAttempt.Finish(now);
        Status = EmailStatus.Sent;
        SentAt = now;
        NextAttemptAt = null;
    }

    /// <summary>Records a failure: schedules a retry or, if the limit is exhausted, marks the email as failed.</summary>
    public void MarkAttemptFailed(DateTimeOffset now, string error, RetryBackoff backoff)
    {
        EnsureProcessing();

        CurrentAttempt.Finish(now, error);

        if (RetriesExhausted)
        {
            GiveUp();
            return;
        }

        Status = EmailStatus.Pending;
        NextAttemptAt = now + backoff.GetDelay(AttemptCount);
    }

    private bool RetriesExhausted => AttemptCount > MaxRetries;

    private DeliveryAttempt CurrentAttempt => _attempts.Single(a => a.Number == AttemptCount);

    private void GiveUp()
    {
        Status = EmailStatus.Failed;
        NextAttemptAt = null;
    }

    private void EnsureProcessing()
    {
        if (Status != EmailStatus.Processing)
            throw new DomainException($"The operation is not available for an email with status {Status}.");
    }
}
