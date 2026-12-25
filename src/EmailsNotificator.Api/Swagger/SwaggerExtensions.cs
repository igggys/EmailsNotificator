using EmailsNotificator.Api.Auth;
using EmailsNotificator.Presentation.Emails;
using Microsoft.OpenApi;

namespace EmailsNotificator.Api.Swagger;

public static class SwaggerExtensions
{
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

            options.AddSecurityDefinition(BasicAuthenticationHandler.SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "basic",
                Description = "Username is the ClientId of the service, password is its secret."
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BasicAuthenticationHandler.SchemeName, document)] = []
            });
        });
    }
}
