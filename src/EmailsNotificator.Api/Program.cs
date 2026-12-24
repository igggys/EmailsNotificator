using System.Text;
using System.Text.Json.Serialization;
using EmailsNotificator.Api;
using EmailsNotificator.Api.Auth;
using EmailsNotificator.Api.Health;
using EmailsNotificator.Api.Swagger;
using EmailsNotificator.Application;
using EmailsNotificator.Infrastructure;
using EmailsNotificator.Options;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Events;

// Otherwise Cyrillic text may turn into question marks in the Windows console.
Console.OutputEncoding = Encoding.UTF8;

// Temporary logger: writes to the console until the configuration is loaded.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));

    builder.Services.AddApplication(builder.Configuration);
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddServiceAuth(builder.Configuration);

    // Let deliveries already in progress finish on shutdown.
    builder.Services.AddOptions<HostOptions>().Configure<IOptions<EmailDeliveryOptions>>(
        (host, delivery) => host.ShutdownTimeout = delivery.Value.SendTimeout + TimeSpan.FromSeconds(15));

    builder.Services.AddControllers()
        .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<DomainExceptionHandler>();
    builder.Services.AddSwagger();

    var database = builder.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new();
    var swagger = builder.Configuration.GetSection(SwaggerOptions.SectionName).Get<SwaggerOptions>() ?? new();
    var healthUi = builder.Configuration.GetSection(HealthUiOptions.SectionName).Get<HealthUiOptions>() ?? new();

    if (healthUi.Enabled)
        builder.Services.AddHealthUi();

    var app = builder.Build();

    if (database.MigrateOnStartup)
        await app.Services.MigrateDatabaseAsync();

    // One entry per request. Bodies and headers are not logged: they contain emails, secrets and tokens.
    app.UseSerilogRequestLogging(options =>
    {
        options.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} from {ClientId} -> {StatusCode} in {Elapsed:0} ms";
        // Failed health checks are already logged by the health check system itself.
        options.GetLevel = (context, _, exception) =>
            context.Request.Path.StartsWithSegments(HealthEndpoints.BasePath) ? LogEventLevel.Verbose
            : exception is not null || context.Response.StatusCode >= 500 ? LogEventLevel.Error
            : LogEventLevel.Information;
        options.EnrichDiagnosticContext = (diagnostics, context) =>
            diagnostics.Set("ClientId", context.User.FindFirst(AuthClaims.ClientId)?.Value ?? "anonymous");
    });

    app.UseExceptionHandler();
    app.UseStatusCodePages();

    if (swagger.Enabled)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options => options.DisplayRequestDuration());
    }

    app.UseHttpsRedirection();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    app.MapHealthEndpoints();
    if (healthUi.Enabled)
        app.MapHealthUi();

    await app.RunAsync();
}
// HostAbortedException is a normal shutdown when running dotnet ef.
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "The service terminated unexpectedly");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
