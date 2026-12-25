using System.Security.Claims;
using EmailsNotificator.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace EmailsNotificator.Api.Auth;

public static class ServiceAuthExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddServiceAuth(IConfiguration configuration)
        {
            services.AddOptions<ServiceAuthOptions>()
                .Bind(configuration.GetSection(ServiceAuthOptions.SectionName))
                .ValidateDataAnnotations()
                .Validate(
                    auth => !auth.Clients.SelectMany(client => client.Scopes).Except(AuthScopes.All).Any(),
                    $"Allowed scopes: {string.Join(", ", AuthScopes.All)}.")
                .ValidateOnStart();

            services.AddAuthentication(BasicAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, BasicAuthenticationHandler>(BasicAuthenticationHandler.SchemeName, null);

            var authorization = services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            foreach (var scope in AuthScopes.All)
                authorization.AddPolicy(scope, policy => policy.RequireClaim(AuthClaims.Scope, scope));

            return services;
        }
    }

    extension(ClaimsPrincipal user)
    {
        public string ClientId =>
            user.FindFirstValue(AuthClaims.ClientId)
            ?? throw new InvalidOperationException("The user has no client_id.");
    }
}
