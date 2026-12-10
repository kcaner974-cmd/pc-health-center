using BilgisayarSaglikKontrol.Shared;

namespace BilgisayarSaglikKontrol;

public sealed class MemoryMonitorService
{
    public Task<MemorySnapshot> ReadAsync(
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Read(cancellationToken), cancellationToken);

    private static MemorySnapshot Read(CancellationToken cancellationToken)
    {
        PhysicalMemoryMetrics memory = PhysicalMemoryMetricsReader.Read();

        IReadOnlyList<MemoryProcessInfo> processes = ProcessMemoryMetricsReader
            .Read(cancellationToken)
            .Select(process => new MemoryProcessInfo
            {
                Program = process.ProcessName,
                Id = process.ProcessId,
                RAM_MB = Math.Round(process.WorkingSetBytes / 1_048_576D, 2)
            })
            .ToList();

        return new MemorySnapshot(
            DateTimeOffset.Now,
            Math.Round(memory.TotalBytes / 1_073_741_824D, 2),
            Math.Round(memory.UsedBytes / 1_073_741_824D, 2),
            Math.Round(memory.AvailableBytes / 1_073_741_824D, 2),
            Math.Round(memory.UsagePercent, 1),
            processes
                .OrderByDescending(x => x.RAM_MB)
                .Take(15)
                .ToList());
    }
}

public sealed record MemorySnapshot(
    DateTimeOffset Timestamp,
    double TotalGb,
    double UsedGb,
    double AvailableGb,
    double UsagePercentage,
    IReadOnlyList<MemoryProcessInfo> Processes);
