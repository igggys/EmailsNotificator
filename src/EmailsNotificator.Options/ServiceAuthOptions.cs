using System.ComponentModel.DataAnnotations;

namespace EmailsNotificator.Options;

/// <summary>Service authorization ("ServiceAuth" section).</summary>
public sealed class ServiceAuthOptions : IValidatableObject
{
    public const string SectionName = "ServiceAuth";
    private const int MinKeyBytes = 32;

    [Required]
    public string Issuer { get; set; } = "";

    [Required]
    public string Audience { get; set; } = "";

    /// <summary>Token signing key: Base64, at least 32 bytes.</summary>
    [Required]
    public string SigningKey { get; set; } = "";

    [Range(1, 1440)]
    public int TokenLifetimeMinutes { get; set; } = 60;

    public List<ServiceClient> Clients { get; set; } = [];

    public byte[] GetSigningKeyBytes() => Convert.FromBase64String(SigningKey);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var buffer = new byte[SigningKey.Length];
        if (!Convert.TryFromBase64String(SigningKey, buffer, out var length) || length < MinKeyBytes)
            yield return new ValidationResult($"SigningKey must be a Base64 string of at least {MinKeyBytes} bytes.");

        if (Clients.Any(c => string.IsNullOrWhiteSpace(c.ClientId) || c.ClientId.Length > 100
                             || c.SecretHash.Length != 64 || !c.SecretHash.All(char.IsAsciiHexDigit)))
            yield return new ValidationResult("Each client requires a ClientId (up to 100 characters) and a SecretHash (SHA-256, 64 hex characters).");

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
