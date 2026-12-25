using System.ComponentModel.DataAnnotations;

namespace EmailsNotificator.Options;

/// <summary>Services allowed to use the API ("ServiceAuth" section).</summary>
public sealed class ServiceAuthOptions : IValidatableObject
{
    public const string SectionName = "ServiceAuth";

    public List<ServiceClient> Clients { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // A colon separates the ClientId from the secret in the Basic header.
        if (Clients.Any(c => string.IsNullOrWhiteSpace(c.ClientId) || c.ClientId.Length > 100 || c.ClientId.Contains(':')
                             || c.SecretHash.Length != 64 || !c.SecretHash.All(char.IsAsciiHexDigit)))
            yield return new ValidationResult("Each client requires a ClientId (up to 100 characters, without colons) and a SecretHash (SHA-256, 64 hex characters).");

        if (Clients.DistinctBy(c => c.ClientId, StringComparer.OrdinalIgnoreCase).Count() != Clients.Count)
            yield return new ValidationResult("ClientId values must be unique.");
    }
}

public sealed class ServiceClient
{
    public string ClientId { get; set; } = "";

    /// <summary>SHA-256 of the secret in hex. The secret itself is not stored in the configuration.</summary>
    public string SecretHash { get; set; } = "";

    public List<string> Scopes { get; set; } = [];
}
