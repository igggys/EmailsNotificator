using EmailsNotificator.Api.Auth;
using EmailsNotificator.Presentation.Emails;
using Microsoft.OpenApi;

namespace EmailsNotificator.Api.Swagger;

public static class SwaggerExtensions
{
    private const string SchemeName = "oauth2";

    extension(IServiceCollection services)
    {
        public IServiceCollection AddSwagger() => services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "EmailsNotificator API",
                Version = "v1",
                Description = "Email sending service with retries."
            });

            options.IncludeXmlComments(typeof(SwaggerExtensions).Assembly, includeControllerXmlComments: true);
            options.IncludeXmlComments(typeof(EmailResponse).Assembly);

            options.AddSecurityDefinition(SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Description = "Enter the client_id and client_secret of the service and select the required scopes.",
                Flows = new OpenApiOAuthFlows
                {
                    ClientCredentials = new OpenApiOAuthFlow
                    {
                        TokenUrl = new Uri("/connect/token", UriKind.Relative),
                        Scopes = new Dictionary<string, string>
                        {
                            [AuthScopes.Send] = "Send emails",
                            [AuthScopes.Read] = "View status"
                        }
                    }
                }
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, document)] = [.. AuthScopes.All]
            });
        });
    }
}
