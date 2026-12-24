using EmailsNotificator.Application.Emails;

namespace EmailsNotificator.Application.Abstractions;

/// <summary>Reads without loading the aggregate (or attachment contents).</summary>
public interface IEmailQueries
{
    /// <summary>Returns the email only if it was created by the specified service.</summary>
    Task<EmailDetails?> GetAsync(Guid id, string clientId, CancellationToken cancellationToken);
}
