using System.ComponentModel.DataAnnotations;
using EmailsNotificator.Application.Emails;
using EmailsNotificator.Domain.Emails;
using Microsoft.AspNetCore.Http;

namespace EmailsNotificator.Presentation.Emails;

/// <summary>An email in multipart/form-data format; files are sent as is.</summary>
public sealed class SendEmailRequest
{
    /// <summary>Recipients.</summary>
    /// <example>["user@example.com"]</example>
    [Required, MinLength(1)]
    public List<string> To { get; init; } = [];

    /// <summary>Carbon copy.</summary>
    /// <example>[]</example>
    public List<string>? Cc { get; init; }

    /// <summary>Blind carbon copy.</summary>
    /// <example>[]</example>
    public List<string>? Bcc { get; init; }

    /// <summary>Subject.</summary>
    /// <example>Test</example>
    [Required, MaxLength(EmailMessage.MaxSubjectLength)]
    public string? Subject { get; init; }

    /// <summary>Message text.</summary>
    /// <example>Hello!</example>
    [Required]
    public string? Body { get; init; }

    /// <summary>true if Body contains HTML.</summary>
    /// <example>false</example>
    public bool IsHtml { get; init; }

    /// <summary>Number of retries after a failed send. If omitted, the default value from the settings is used.</summary>
    /// <example>3</example>
    [Range(0, EmailMessage.MaxAllowedRetries)]
    public int? MaxRetries { get; init; }

    /// <summary>Attachments (optional).</summary>
    public List<IFormFile>? Attachments { get; init; }

    public async Task<QueueEmailCommand> ToCommandAsync(
        string clientId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var attachments = new List<AttachmentData>();
        foreach (var file in Attachments ?? [])
        {
            using var content = new MemoryStream((int)file.Length);
            await file.CopyToAsync(content, cancellationToken);
            attachments.Add(new AttachmentData(file.FileName, file.ContentType, content.ToArray()));
        }

        return new QueueEmailCommand(
            clientId, idempotencyKey, To, WithoutBlanks(Cc), WithoutBlanks(Bcc), Subject, Body, IsHtml, MaxRetries, attachments);
    }

    // HTML forms send an empty field as an empty string.
    private static List<string> WithoutBlanks(List<string>? addresses) =>
        [.. (addresses ?? []).Where(address => !string.IsNullOrWhiteSpace(address))];
}
