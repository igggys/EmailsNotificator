using System.Security.Cryptography;
using System.Text;
using EmailsNotificator.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EmailsNotificator.Api.Auth;

/// <summary>Validates service credentials and issues JWTs.</summary>
public sealed class TokenIssuer(IOptions<ServiceAuthOptions> options, TimeProvider timeProvider)
{
    public ServiceClient? Authenticate(string? clientId, string? clientSecret)
    {
        if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
            return null;

        var client = options.Value.Clients.SingleOrDefault(c => c.ClientId == clientId);
        if (client is null)
            return null;

        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(clientSecret));
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(client.SecretHash)) ? client : null;
    }

    public (string Token, int ExpiresInSeconds) Issue(ServiceClient client, IEnumerable<string> scopes)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var expires = now.AddMinutes(settings.TokenLifetimeMinutes);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = client.ClientId,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
                [AuthClaims.ClientId] = client.ClientId,
                [AuthClaims.Scope] = string.Join(' ', scopes)
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(settings.GetSigningKeyBytes()), SecurityAlgorithms.HmacSha256)
        });

        return (token, (int)(expires - now).TotalSeconds);
    }
}
