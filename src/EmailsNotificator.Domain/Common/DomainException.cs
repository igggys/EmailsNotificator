namespace EmailsNotificator.Domain.Common;

/// <summary>Violation of a domain business rule.</summary>
public sealed class DomainException(string message) : Exception(message);
