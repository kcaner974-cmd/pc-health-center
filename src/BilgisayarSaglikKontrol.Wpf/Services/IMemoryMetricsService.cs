using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IMemoryMetricsService
{
    Task<PhysicalMemoryMetrics> GetMetricsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProcessMemoryGroup>> GetTopProcessesAsync(
        int maximumProcessCount,
        CancellationToken cancellationToken = default);
}
