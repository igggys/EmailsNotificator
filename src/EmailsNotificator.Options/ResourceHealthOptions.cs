using System.ComponentModel.DataAnnotations;

namespace EmailsNotificator.Options;

/// <summary>Thresholds beyond which the state becomes Degraded ("ResourceHealth" section).</summary>
public sealed class ResourceHealthOptions
{
    public const string SectionName = "ResourceHealth";

    /// <summary>Maximum allowed CPU load of the machine, %.</summary>
    [Range(1, 100)]
    public int MaxCpuUsedPercent { get; set; } = 90;

    /// <summary>Maximum allowed share of used physical memory of the machine, %.</summary>
    [Range(1, 100)]
    public int MaxMemoryUsedPercent { get; set; } = 90;

    /// <summary>Minimum free space on each disk, %.</summary>
    [Range(0, 99)]
    public int MinDiskFreePercent { get; set; } = 10;
}
