namespace EmailsNotificator.Application.Emails;

public sealed record QueueEmailCommand(
    string ClientId,
    string? IdempotencyKey,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    IReadOnlyList<string> Bcc,
    string? Subject,
    string? Body,
    bool IsHtml,
    int? MaxRetries,
    IReadOnlyList<AttachmentData> Attachments);

public sealed record AttachmentData(string? FileName, string? ContentType, byte[]? Content);
