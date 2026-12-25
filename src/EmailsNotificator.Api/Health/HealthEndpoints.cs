using EmailsNotificator.Infrastructure;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EmailsNotificator.Api.Health;

public static class HealthEndpoints
{
    public const string BasePath = "/health";
    private const string UiPath = "/health-ui";

    extension(IServiceCollection services)
    {
        /// <summary>Status page. The polled addresses are set in the HealthChecksUI section; history is kept in memory.</summary>
        public void AddHealthUi() => services.AddHealthChecksUI().AddInMemoryStorage();
    }

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>Endpoints for monitoring and the orchestrator; no credentials required.</summary>
        public void MapHealthEndpoints()
        {
            // All checks. An SMTP failure or low CPU, memory or disk resources give Degraded with code 200: emails are still accepted.
            endpoints.Map(BasePath, _ => true);

            // The process responds. Dependencies are not checked: restarting the service would not fix them.
            endpoints.Map($"{BasePath}/live", _ => false);

            // The service can accept requests.
            endpoints.Map($"{BasePath}/ready", check => check.Tags.Contains(DependencyInjection.ReadyTag));
        }

        /// <summary>Open without credentials: a browser cannot send them when following a regular link.</summary>
        public void MapHealthUi() =>
            endpoints.MapHealthChecksUI(options =>
            {
                options.UIPath = UiPath;
                options.ApiPath = $"{UiPath}/api";
                options.ResourcesPath = $"{UiPath}/resources";
                options.WebhookPath = $"{UiPath}/webhooks";
                options.PageTitle = "EmailsNotificator — status";
            }).AllowAnonymous();

        // HealthChecks UI format. The endpoints are open without credentials, so exception texts are not returned.
        private void Map(string path, Func<HealthCheckRegistration, bool> predicate) =>
            endpoints.MapHealthChecks(path, new HealthCheckOptions
            {
                Predicate = predicate,
                ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponseNoExceptionDetails
            }).AllowAnonymous();
    }
}
