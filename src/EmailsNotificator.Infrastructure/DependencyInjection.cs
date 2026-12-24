using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Infrastructure.Delivery;
using EmailsNotificator.Infrastructure.Health;
using EmailsNotificator.Infrastructure.Persistence;
using EmailsNotificator.Infrastructure.Smtp;
using EmailsNotificator.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EmailsNotificator.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "EmailsDb";

    /// <summary>Tag for the checks without which the service cannot accept requests.</summary>
    public const string ReadyTag = "ready";

    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(5);

    extension(IServiceCollection services)
    {
        public IServiceCollection AddInfrastructure(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString(ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not set.");

            services.AddDbContext<EmailsDbContext>(options =>
                options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

            services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<EmailsDbContext>());
            services.AddScoped<IEmailMessageRepository, EmailMessageRepository>();
            services.AddScoped<IEmailQueries, EmailQueries>();

            services.AddOptions<SmtpOptions>()
                .Bind(configuration.GetSection(SmtpOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddSingleton<IEmailSender, SmtpEmailSender>();

            services.AddHostedService<EmailDeliveryWorker>();

            services.AddOptions<ResourceHealthOptions>()
                .Bind(configuration.GetSection(ResourceHealthOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>(
                    "database", HealthStatus.Unhealthy, tags: [ReadyTag], timeout: HealthCheckTimeout)
                .AddCheck<SmtpHealthCheck>(
                    "smtp", HealthStatus.Degraded, tags: [], timeout: HealthCheckTimeout)
                .AddCheck<CpuHealthCheck>(
                    "cpu", HealthStatus.Degraded, tags: [], timeout: HealthCheckTimeout)
                .AddCheck<MemoryHealthCheck>(
                    "memory", HealthStatus.Degraded, tags: [], timeout: HealthCheckTimeout)
                .AddCheck<DiskHealthCheck>(
                    "disks", HealthStatus.Degraded, tags: [], timeout: HealthCheckTimeout);
            return services;
        }
    }

    extension(IServiceProvider services)
    {
        public async Task MigrateDatabaseAsync(CancellationToken cancellationToken = default)
        {
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<EmailsDbContext>().Database.MigrateAsync(cancellationToken);
        }
    }
}
