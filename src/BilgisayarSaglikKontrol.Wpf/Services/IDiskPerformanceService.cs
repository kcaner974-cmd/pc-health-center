namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IDiskPerformanceService
{
    Task<DiskPerformanceMetrics?> GetMetricsAsync(
        CancellationToken cancellationToken = default);

    Task<double?> GetActivityPercentAsync(
        CancellationToken cancellationToken = default);
}

public sealed record DiskPerformanceMetrics(
    double? ActivityPercent,
    double? ReadBytesPerSecond,
    double? WriteBytesPerSecond);
