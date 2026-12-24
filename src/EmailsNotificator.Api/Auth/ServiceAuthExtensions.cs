using System.Security.Claims;
using EmailsNotificator.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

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
            services.AddSingleton<TokenIssuer>();

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<IOptions<ServiceAuthOptions>>((jwt, auth) =>
                {
                    jwt.MapInboundClaims = false;
                    jwt.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = auth.Value.Issuer,
                        ValidAudience = auth.Value.Audience,
                        IssuerSigningKey = new SymmetricSecurityKey(auth.Value.GetSigningKeyBytes()),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                        ClockSkew = TimeSpan.FromSeconds(30)
                    };
                });

            var authorization = services.AddAuthorizationBuilder()
                .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            foreach (var scope in AuthScopes.All)
                authorization.AddPolicy(scope, policy => policy
                    .RequireClaim(AuthClaims.ClientId)
                    .RequireAssertion(context => context.User.HasScope(scope)));

            return services;
        }
    }

    extension(ClaimsPrincipal user)
    {
        public string ClientId =>
            user.FindFirstValue(AuthClaims.ClientId)
            ?? throw new InvalidOperationException("The token has no client_id.");

        public bool HasScope(string scope) =>
            user.FindFirstValue(AuthClaims.Scope)?.Split(' ').Contains(scope) ?? false;
    }
}
