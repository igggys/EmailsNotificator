namespace EmailsNotificator.Domain.Emails;

/// <summary>Exponential delay between attempts: Initial, 2×Initial, 4×Initial… but no more than Max.</summary>
public sealed record RetryBackoff(TimeSpan Initial, TimeSpan Max)
{
    /// <param name="retryNumber">Retry number, starting from 1.</param>
    public TimeSpan GetDelay(int retryNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(retryNumber, 1);

        var seconds = Initial.TotalSeconds * Math.Pow(2, retryNumber - 1);
        return seconds >= Max.TotalSeconds ? Max : TimeSpan.FromSeconds(seconds);
    }
}
