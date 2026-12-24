using System.ComponentModel.DataAnnotations;
using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Options;

/// <summary>Delivery settings ("EmailDelivery" section).</summary>
public sealed class EmailDeliveryOptions : IValidatableObject
{
    public const string SectionName = "EmailDelivery";

    /// <summary>Number of retries if it is not specified in the request.</summary>
    [Range(0, EmailMessage.MaxAllowedRetries)]
    public int DefaultMaxRetries { get; set; } = 3;

    /// <summary>Delay before the first retry; it doubles before each subsequent one.</summary>
    public TimeSpan InitialRetryDelay { get; set; } = TimeSpan.FromMinutes(1);

    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Maximum duration of a single send.</summary>
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Time after which an unfinished attempt is considered interrupted.</summary>
    public TimeSpan AttemptLease { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How often to check the queue.</summary>
    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 20;

    [Range(1, 100)]
    public int MaxParallelism { get; set; } = 4;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (InitialRetryDelay <= TimeSpan.Zero || MaxRetryDelay < InitialRetryDelay)
            yield return new ValidationResult("0 < InitialRetryDelay <= MaxRetryDelay is required.");

        if (PollingInterval <= TimeSpan.Zero)
            yield return new ValidationResult("PollingInterval must be greater than zero.");

        // Otherwise another instance would pick up an email that is still being sent and send it twice.
        if (SendTimeout <= TimeSpan.Zero || AttemptLease < SendTimeout * 2)
            yield return new ValidationResult("SendTimeout > 0 and AttemptLease >= 2 × SendTimeout are required.");
    }
}
