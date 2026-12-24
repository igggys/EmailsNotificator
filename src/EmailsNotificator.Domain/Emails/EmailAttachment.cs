using EmailsNotificator.Domain.Common;

namespace EmailsNotificator.Domain.Emails;

/// <summary>A file attached to an email.</summary>
public sealed class EmailAttachment
{
    public const int MaxFileNameLength = 255;
    public const int MaxContentTypeLength = 255;
    public const string DefaultContentType = "application/octet-stream";

    public Guid Id { get; private set; }
    public string FileName { get; private set; }
    public string ContentType { get; private set; }
    public byte[] Content { get; private set; }

    private EmailAttachment(Guid id, string fileName, string contentType, byte[] content)
    {
        Id = id;
        FileName = fileName;
        ContentType = contentType;
        Content = content;
    }

    public static EmailAttachment Create(string? fileName, string? contentType, byte[]? content)
    {
        // The sender may pass a full path: the recipient only needs the file name.
        var name = fileName?.Split('/', '\\')[^1].Trim();

        if (string.IsNullOrEmpty(name) || name.Length > MaxFileNameLength || name.Any(char.IsControl))
            throw new DomainException($"Invalid attachment name: '{fileName}'.");

        if (content is not { Length: > 0 })
            throw new DomainException($"Attachment '{name}' is empty.");

        var type = string.IsNullOrWhiteSpace(contentType) ? DefaultContentType : contentType.Trim();
        if (type.Length > MaxContentTypeLength || type.Any(char.IsControl))
            throw new DomainException($"Invalid content type of attachment '{name}'.");

        return new EmailAttachment(Guid.CreateVersion7(), name, type, content);
    }
}
