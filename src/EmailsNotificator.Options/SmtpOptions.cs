using System.ComponentModel.DataAnnotations;

namespace EmailsNotificator.Options;

/// <summary>SMTP settings ("Smtp" section). Keep the password in user-secrets or environment variables.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    [Required]
    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

    public string? Username { get; set; }

    public string? Password { get; set; }

    [Required, EmailAddress]
    public string FromAddress { get; set; } = "";

    public string? FromName { get; set; }
}
