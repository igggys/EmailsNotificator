using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace EmailsNotificator.Infrastructure.Health;

/// <summary>
/// CPU time counters since the machine started, summed over all cores.
/// The load is the difference between two readings.
/// </summary>
internal readonly partial record struct SystemCpu(ulong Total, ulong Idle)
{
    public static SystemCpu Read() => OperatingSystem.IsWindows() ? ReadWindows() : ReadLinux();

    public double UsedPercentSince(SystemCpu earlier)
    {
        var total = (double)Total - earlier.Total;
        var idle = (double)Idle - earlier.Idle;
        return total > 0 ? Math.Clamp(100 * (total - idle) / total, 0, 100) : 0;
    }

    private static SystemCpu ReadWindows() =>
        // Kernel time already includes idle time.
        GetSystemTimes(out var idle, out var kernel, out var user)
            ? new SystemCpu(kernel + user, idle)
            : throw new Win32Exception(Marshal.GetLastPInvokeError());

    private static SystemCpu ReadLinux()
    {
        // The line "cpu user nice system idle iowait irq softirq steal guest guest_nice";
        // guest is already included in user, so only the first eight values are taken.
        var values = File.ReadLines("/proc/stat").First()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Skip(1).Take(8)
            .Select(value => ulong.Parse(value, CultureInfo.InvariantCulture))
            .ToArray();
        return new SystemCpu(values.Aggregate(0UL, (sum, value) => sum + value), values[3] + values[4]);
    }

    // FILETIME is a 64-bit number.
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);
}
