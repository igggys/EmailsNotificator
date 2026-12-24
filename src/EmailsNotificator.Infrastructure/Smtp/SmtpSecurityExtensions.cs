using EmailsNotificator.Options;
using MailKit.Security;

namespace EmailsNotificator.Infrastructure.Smtp;

internal static class SmtpSecurityExtensions
{
    extension(SmtpSecurity security)
    {
        public SecureSocketOptions ToMailKit() => security switch
        {
            SmtpSecurity.None => SecureSocketOptions.None,
            SmtpSecurity.Auto => SecureSocketOptions.Auto,
            SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
            SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
            SmtpSecurity.StartTlsWhenAvailable => SecureSocketOptions.StartTlsWhenAvailable,
            _ => throw new ArgumentOutOfRangeException(nameof(security), security, null)
        };
    }
}
