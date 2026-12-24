namespace EmailsNotificator.Domain.Emails;

/// <summary>A single attempt to send an email. Changed only through the <see cref="EmailMessage"/> aggregate.</summary>
public sealed class DeliveryAttempt
{
    public const int MaxErrorLength = 2000;

    public int Number { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    public string? Error
    {
        get;
        private set => field = value is { Length: > MaxErrorLength } ? value[..MaxErrorLength] : value;
    }

    internal DeliveryAttempt(int number, DateTimeOffset startedAt)
    {
        Number = number;
        StartedAt = startedAt;
    }

    internal void Finish(DateTimeOffset now, string? error = null)
    {
        FinishedAt = now;
        Error = error;
    }
}
