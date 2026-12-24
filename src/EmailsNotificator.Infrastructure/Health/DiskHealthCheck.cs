using EmailsNotificator.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Infrastructure.Health;

/// <summary>Free space on local disks. Removable and network drives are ignored.</summary>
internal sealed class DiskHealthCheck(IOptions<ResourceHealthOptions> options) : IHealthCheck
{
    private const double Gigabyte = 1024 * 1024 * 1024;

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var disks = DriveInfo.GetDrives()
            .Where(drive => drive is { DriveType: DriveType.Fixed, IsReady: true, TotalSize: > 0 })
            .Select(drive => (
                drive.Name,
                Free: drive.TotalFreeSpace,
                Total: drive.TotalSize,
                FreePercent: 100.0 * drive.TotalFreeSpace / drive.TotalSize))
            .ToList();

        var description = string.Join("; ", disks.Select(disk =>
            $"{disk.Name} {disk.FreePercent:F0}% free ({disk.Free / Gigabyte:F1} of {disk.Total / Gigabyte:F1} GB)"));

        return Task.FromResult(new HealthCheckResult(
            disks.All(disk => disk.FreePercent >= options.Value.MinDiskFreePercent)
                ? HealthStatus.Healthy
                : context.Registration.FailureStatus,
            description));
    }
}
