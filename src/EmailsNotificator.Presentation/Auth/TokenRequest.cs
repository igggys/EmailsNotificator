using Microsoft.AspNetCore.Mvc;

namespace EmailsNotificator.Presentation.Auth;

public sealed class TokenRequest
{
    [FromForm(Name = "grant_type")]
    public string? GrantType { get; init; }

    [FromForm(Name = "client_id")]
    public string? ClientId { get; init; }

    [FromForm(Name = "client_secret")]
    public string? ClientSecret { get; init; }

    /// <summary>Space-separated scopes; if omitted, all allowed scopes are granted.</summary>
    [FromForm(Name = "scope")]
    public string? Scope { get; init; }
}
