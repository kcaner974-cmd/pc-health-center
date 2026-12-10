namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface ICpuPerformanceService
{
    Task<double> GetUsagePercentAsync(CancellationToken cancellationToken = default);

    double? GetCurrentFrequencyMhz();
}
