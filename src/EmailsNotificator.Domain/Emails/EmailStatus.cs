namespace EmailsNotificator.Domain.Emails;

public enum EmailStatus
{
    /// <summary>Waiting for the first or a repeated attempt.</summary>
    Pending,

    /// <summary>Being sent right now.</summary>
    Processing,

    /// <summary>Accepted by the SMTP server.</summary>
    Sent,

    /// <summary>All attempts are exhausted.</summary>
    Failed
}
