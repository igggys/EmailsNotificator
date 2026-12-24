using EmailsNotificator.Domain.Emails;

namespace EmailsNotificator.Tests;

internal static class TestData
{
    public static EmailRecipient Recipient(string address, RecipientType type = RecipientType.To) =>
        new(EmailAddress.Create(address), type);

    public static EmailMessage Message(
        DateTimeOffset now,
        int maxRetries = 0,
        string subject = "Café",
        string body = "Naïve text",
        EmailRecipient[]? recipients = null,
        EmailAttachment[]? attachments = null) =>
        EmailMessage.Create("test-service", subject, body, isHtml: false,
            recipients ?? [Recipient("user@example.com")], attachments ?? [], maxRetries, now);
}
