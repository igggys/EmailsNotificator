using System.Net.Http.Headers;
using System.Text;
using EmailsNotificator.Presentation.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmailsNotificator.Api.Auth;

/// <summary>Issues tokens using OAuth 2.0 client credentials (RFC 6749, section 4.4).</summary>
[ApiController]
[AllowAnonymous]
[Route("connect/token")]
public sealed class TokenController(TokenIssuer issuer) : ControllerBase
{
    /// <summary>Get an access token.</summary>
    /// <remarks>Credentials are passed in the Authorization: Basic header or in the client_id and client_secret fields.</remarks>
    [HttpPost]
    [Consumes("application/x-www-form-urlencoded")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<TokenError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<TokenError>(StatusCodes.Status401Unauthorized)]
    public IActionResult Create([FromForm] TokenRequest request)
    {
        Response.Headers.CacheControl = "no-store";

        if (request.GrantType != "client_credentials")
            return BadRequest(new TokenError("unsupported_grant_type"));

        var (clientId, clientSecret) = ReadBasicCredentials() ?? (request.ClientId, request.ClientSecret);

        if (issuer.Authenticate(clientId, clientSecret) is not { } client)
        {
            Response.Headers.WWWAuthenticate = "Basic";
            return Unauthorized(new TokenError("invalid_client"));
        }

        // Without an explicit scope, all scopes allowed for the service are granted.
        var requested = request.Scope?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var scopes = requested is [] ? [.. client.Scopes] : requested;

        if (scopes.Except(client.Scopes).Any())
            return BadRequest(new TokenError("invalid_scope"));

        var (token, expiresIn) = issuer.Issue(client, scopes);
        return Ok(new TokenResponse(token, "Bearer", expiresIn, string.Join(' ', scopes)));
    }

    private (string?, string?)? ReadBasicCredentials()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !"Basic".Equals(header.Scheme, StringComparison.OrdinalIgnoreCase)
            || header.Parameter is null)
            return null;

        var buffer = new byte[header.Parameter.Length];
        if (!Convert.TryFromBase64String(header.Parameter, buffer, out var length))
            return null;

        return Encoding.UTF8.GetString(buffer, 0, length).Split(':', 2) is [var id, var secret]
            ? (Uri.UnescapeDataString(id), Uri.UnescapeDataString(secret))
            : null;
    }
}
