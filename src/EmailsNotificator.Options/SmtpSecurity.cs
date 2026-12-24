namespace EmailsNotificator.Options;

/// <summary>SMTP server connection security.</summary>
public enum SmtpSecurity
{
    /// <summary>No encryption.</summary>
    None,

    /// <summary>Choose based on the port and server capabilities.</summary>
    Auto,

    /// <summary>TLS from the very start of the connection (usually port 465).</summary>
    SslOnConnect,

    /// <summary>Mandatory upgrade to TLS with the STARTTLS command (usually port 587).</summary>
    StartTls,

    /// <summary>STARTTLS if the server supports it, otherwise no encryption.</summary>
    StartTlsWhenAvailable
}
