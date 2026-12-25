using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using EmailsNotificator.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Api.Auth;

/// <summary>Authenticates a service by its ClientId and secret in the Authorization: Basic header (RFC 7617).</summary>
public sealed class BasicAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptions<ServiceAuthOptions> auth) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Basic";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(Authenticate());

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Basic realm=\"EmailsNotificator\", charset=\"UTF-8\"";
        return base.HandleChallengeAsync(properties);
    }

    private AuthenticateResult Authenticate()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !SchemeName.Equals(header.Scheme, StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        if (ReadCredentials(header.Parameter) is not var (clientId, secret) || FindClient(clientId, secret) is not { } client)
            return AuthenticateResult.Fail("Invalid client credentials.");

        var identity = new ClaimsIdentity(
            [new(AuthClaims.ClientId, client.ClientId), .. client.Scopes.Select(scope => new Claim(AuthClaims.Scope, scope))],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    private static (string ClientId, string Secret)? ReadCredentials(string? parameter)
    {
        var buffer = new byte[parameter?.Length ?? 0];
        if (!Convert.TryFromBase64String(parameter ?? "", buffer, out var length))
            return null;

        // The secret may contain colons, the ClientId may not.
        return Encoding.UTF8.GetString(buffer, 0, length).Split(':', 2) is [var id, var secret] ? (id, secret) : null;
    }

    private ServiceClient? FindClient(string clientId, string secret)
    {
        var client = auth.Value.Clients.SingleOrDefault(c => c.ClientId == clientId);
        if (client is null)
            return null;

        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(client.SecretHash)) ? client : null;
    }
}
