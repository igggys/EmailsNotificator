using EmailsNotificator.Domain.Common;
using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Tests;

public class EmailMessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);
    private static readonly RetryBackoff Backoff = new(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(3));

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Fails_after_first_attempt_plus_configured_retries(int maxRetries)
    {
        var message = TestData.Message(Now, maxRetries: maxRetries);
        var now = Now;
        var attempts = 0;

        while (message.TryBeginAttempt(now, Lease))
        {
            attempts++;
            message.MarkAttemptFailed(now, "error", Backoff);
            now = message.NextAttemptAt ?? now;
        }

        Assert.Equal(maxRetries + 1, attempts);
        Assert.Equal(EmailStatus.Failed, message.Status);
        Assert.Null(message.NextAttemptAt);
        Assert.All(message.Attempts, a => Assert.Equal("error", a.Error));
    }

    [Fact]
    public void Failed_attempt_is_not_repeated_before_delay_expires()
    {
        var message = TestData.Message(Now, maxRetries: 1);
        message.TryBeginAttempt(Now, Lease);
        message.MarkAttemptFailed(Now, "error", Backoff);

        Assert.False(message.TryBeginAttempt(Now.AddSeconds(59), Lease));
        Assert.True(message.TryBeginAttempt(Now.AddSeconds(60), Lease));
    }

    [Fact]
    public void Successful_retry_completes_message()
    {
        var message = TestData.Message(Now, maxRetries: 1);
        message.TryBeginAttempt(Now, Lease);
        message.MarkAttemptFailed(Now, "error", Backoff);
        var retryAt = Now.AddMinutes(1);
        message.TryBeginAttempt(retryAt, Lease);
        message.MarkSent(retryAt);

        Assert.Equal(EmailStatus.Sent, message.Status);
        Assert.Equal(retryAt, message.SentAt);
        Assert.False(message.TryBeginAttempt(retryAt.AddDays(1), Lease));
    }

    [Fact]
    public void Interrupted_attempt_is_resumed_only_after_lease_and_counts_towards_limit()
    {
        var message = TestData.Message(Now, maxRetries: 1);
        message.TryBeginAttempt(Now, Lease);

        Assert.False(message.TryBeginAttempt(Now + Lease - TimeSpan.FromSeconds(1), Lease));
        Assert.True(message.TryBeginAttempt(Now + Lease, Lease));
        Assert.NotNull(message.Attempts[0].Error);

        Assert.False(message.TryBeginAttempt(Now + Lease * 2, Lease));
        Assert.Equal(EmailStatus.Failed, message.Status);
        Assert.Equal(2, message.AttemptCount);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(20, 3)]
    public void Backoff_doubles_up_to_maximum(int retry, int expectedMinutes) =>
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), Backoff.GetDelay(retry));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-at-sign")]
    [InlineData("Name <a@example.com>")]
    [InlineData("a@example.com\r\nBcc: b@example.com")]
    public void Invalid_address_is_rejected(string? address) =>
        Assert.Throws<DomainException>(() => EmailAddress.Create(address));

    [Fact]
    public void Body_and_primary_recipient_are_required()
    {
        Assert.Throws<DomainException>(() => TestData.Message(Now, body: " "));
        Assert.Throws<DomainException>(() => TestData.Message(Now, recipients: [TestData.Recipient("a@example.com", RecipientType.Cc)]));
    }

    [Fact]
    public void Subject_with_line_break_is_rejected() =>
        Assert.Throws<DomainException>(() => TestData.Message(Now, subject: "Subject\r\nBcc: b@example.com"));

    [Fact]
    public void Duplicate_recipient_is_kept_once_as_primary()
    {
        var message = TestData.Message(Now, recipients:
        [
            TestData.Recipient("A@example.com", RecipientType.Bcc),
            TestData.Recipient("a@example.com", RecipientType.To)
        ]);

        Assert.Equal(RecipientType.To, Assert.Single(message.Recipients).Type);
    }

    [Fact]
    public void Attachment_path_is_reduced_to_file_name() =>
        Assert.Equal("résumé.pdf", EmailAttachment.Create(@"C:\temp\résumé.pdf", null, [1]).FileName);
}
