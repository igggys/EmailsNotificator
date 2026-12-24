namespace EmailsNotificator.Api.Auth;

/// <summary>Service permissions. Authorization policy names match the scope names.</summary>
public static class AuthScopes
{
    public const string Send = "emails.send";
    public const string Read = "emails.read";

    public static readonly string[] All = [Send, Read];
}

public static class AuthClaims
{
    public const string ClientId = "client_id";
    public const string Scope = "scope";
}
