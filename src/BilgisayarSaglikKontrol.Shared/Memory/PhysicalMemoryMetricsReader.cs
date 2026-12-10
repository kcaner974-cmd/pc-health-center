using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol.Shared;

public readonly record struct PhysicalMemoryMetrics(
    ulong TotalBytes,
    ulong UsedBytes,
    ulong AvailableBytes,
    double UsagePercent,
    ulong CommitLimitBytes,
    ulong CommitAvailableBytes,
    ulong TotalVirtualBytes,
    ulong AvailableVirtualBytes);

public static class PhysicalMemoryMetricsReader
{
    public static PhysicalMemoryMetrics Read()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };

        if (!GlobalMemoryStatusEx(ref status))
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new InvalidOperationException(
                "Sistem RAM bilgileri Windows'tan alınamadı.",
                new Win32Exception(errorCode));
        }

        ulong usedBytes = status.TotalPhysical - status.AvailablePhysical;
        double usagePercent = status.TotalPhysical == 0
            ? 0D
            : usedBytes / (double)status.TotalPhysical * 100D;

        return new PhysicalMemoryMetrics(
            status.TotalPhysical,
            usedBytes,
            status.AvailablePhysical,
            Math.Clamp(usagePercent, 0D, 100D),
            status.TotalPageFile,
            status.AvailablePageFile,
            status.TotalVirtual,
            status.AvailableVirtual);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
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
