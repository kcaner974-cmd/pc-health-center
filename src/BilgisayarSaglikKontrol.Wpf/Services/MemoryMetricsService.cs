using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class MemoryMetricsService : IMemoryMetricsService
{
    public Task<PhysicalMemoryMetrics> GetMetricsAsync(
        CancellationToken cancellationToken = default) =>
        Task.Run(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return PhysicalMemoryMetricsReader.Read();
            },
            cancellationToken);

    public Task<IReadOnlyList<ProcessMemoryGroup>> GetTopProcessesAsync(
        int maximumProcessCount,
        CancellationToken cancellationToken = default)
    {
        int safeMaximum = Math.Clamp(maximumProcessCount, 1, 100);
        return Task.Run<IReadOnlyList<ProcessMemoryGroup>>(
            () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                PhysicalMemoryMetrics memory = PhysicalMemoryMetricsReader.Read();
                IReadOnlyList<ProcessMemoryMetrics> processes =
                    ProcessMemoryMetricsReader.Read(cancellationToken);

                return processes
                    .GroupBy(
                        process => process.ProcessName,
                        StringComparer.OrdinalIgnoreCase)
                    .Select(group =>
                    {
                        long workingSetBytes = group.Sum(process => process.WorkingSetBytes);
                        double percentage = memory.TotalBytes == 0
                            ? 0D
                            : workingSetBytes / (double)memory.TotalBytes * 100D;
                        return new ProcessMemoryGroup(
                            group.Key,
                            group.Count(),
                            workingSetBytes,
                            percentage);
                    })
                    .OrderByDescending(process => process.WorkingSetBytes)
                    .Take(safeMaximum)
                    .ToList();
            },
            cancellationToken);
    }
}
