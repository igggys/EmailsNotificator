using System.Diagnostics;
using EmailsNotificator.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Infrastructure.Health;

/// <summary>CPU load of the machine, averaged over the measurement time.</summary>
internal sealed class CpuHealthCheck(IOptions<ResourceHealthOptions> options) : IHealthCheck
{
    private static readonly TimeSpan MeasurementTime = TimeSpan.FromSeconds(1);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        var serviceBefore = Environment.CpuUsage.TotalTime;
        var before = SystemCpu.Read();

        await Task.Delay(MeasurementTime, cancellationToken);

        var usedPercent = SystemCpu.Read().UsedPercentSince(before);
        var servicePercent = 100 * (Environment.CpuUsage.TotalTime - serviceBefore)
            / (Stopwatch.GetElapsedTime(started) * Environment.ProcessorCount);

        return new HealthCheckResult(
            usedPercent <= options.Value.MaxCpuUsedPercent ? HealthStatus.Healthy : context.Registration.FailureStatus,
            $"Load {usedPercent:F0}%, of which this service: {servicePercent:F1}%, logical processors: {Environment.ProcessorCount}");
    }
}
