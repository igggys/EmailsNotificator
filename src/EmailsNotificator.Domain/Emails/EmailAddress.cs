using System.Net.Mail;
using EmailsNotificator.Domain.Common;

namespace EmailsNotificator.Domain.Emails;

/// <summary>Value object: a valid email address.</summary>
public sealed record EmailAddress
{
    public const int MaxLength = 320;

    public string Value { get; }

    private EmailAddress(string value) => Value = value;

    public static EmailAddress Create(string? value)
    {
        var trimmed = value?.Trim();

        // Comparing with Address rejects forms such as "Name <a@b.c>".
        if (string.IsNullOrEmpty(trimmed)
            || trimmed.Length > MaxLength
            || trimmed.Any(char.IsControl)
            || !MailAddress.TryCreate(trimmed, out var parsed)
            || parsed.Address != trimmed)
        {
            throw new DomainException($"Invalid email address: '{value}'.");
        }

        return new EmailAddress(trimmed);
    }

    public override string ToString() => Value;
}
