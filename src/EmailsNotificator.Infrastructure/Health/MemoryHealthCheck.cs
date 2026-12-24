using EmailsNotificator.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Infrastructure.Health;

internal sealed class MemoryHealthCheck(IOptions<ResourceHealthOptions> options) : IHealthCheck
{
    private const double Gigabyte = 1024 * 1024 * 1024;

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var memory = SystemMemory.Read();
        var used = memory.TotalBytes - memory.AvailableBytes;
        var usedPercent = 100.0 * used / memory.TotalBytes;

        var description =
            $"Used {usedPercent:F0}% ({used / Gigabyte:F1} of {memory.TotalBytes / Gigabyte:F1} GB), "
            + $"of which this service: {Environment.WorkingSet / 1024 / 1024} MB";

        return Task.FromResult(new HealthCheckResult(
            usedPercent <= options.Value.MaxMemoryUsedPercent ? HealthStatus.Healthy : context.Registration.FailureStatus,
            description));
    }
}
