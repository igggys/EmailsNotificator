namespace EmailsNotificator.Domain.Emails;

public enum RecipientType
{
    To,
    Cc,
    Bcc
}

/// <summary>Value object: an email recipient.</summary>
public sealed record EmailRecipient(EmailAddress Address, RecipientType Type);
