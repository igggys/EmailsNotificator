using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace EmailsNotificator.Infrastructure.Health;

/// <summary>
/// Physical memory of the machine. GC.GetGCMemoryInfo is not suitable:
/// it shows the state at the last garbage collection, not the current one.
/// </summary>
internal readonly partial record struct SystemMemory(ulong TotalBytes, ulong AvailableBytes)
{
    public static SystemMemory Read() => OperatingSystem.IsWindows() ? ReadWindows() : ReadLinux();

    private static SystemMemory ReadWindows()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status)
            ? new SystemMemory(status.TotalPhysical, status.AvailablePhysical)
            : throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    private static SystemMemory ReadLinux()
    {
        // Lines such as "MemTotal:       16318480 kB".
        var values = File.ReadLines("/proc/meminfo")
            .Select(line => line.Split([' ', ':'], StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts is ["MemTotal" or "MemAvailable", ..])
            .ToDictionary(parts => parts[0], parts => ulong.Parse(parts[1], CultureInfo.InvariantCulture) * 1024);
        return new SystemMemory(values["MemTotal"], values["MemAvailable"]);
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);

    /// <summary>MEMORYSTATUSEX from the Windows API.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
