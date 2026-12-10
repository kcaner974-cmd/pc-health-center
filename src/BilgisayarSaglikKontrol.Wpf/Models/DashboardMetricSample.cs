namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record DashboardMetricSample(
    DateTimeOffset Timestamp,
    double? CpuPercent,
    double? MemoryPercent,
    double? DiskActivityPercent,
    double? CpuTemperatureCelsius,
    double? GpuTemperatureCelsius,
    DateTimeOffset? TemperatureSampleTimestamp);
