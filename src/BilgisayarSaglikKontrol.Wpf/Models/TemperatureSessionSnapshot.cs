namespace BilgisayarSaglikKontrol.Wpf.Models;

public enum TemperatureSessionState
{
    Stopped,
    Starting,
    Previewing,
    Recording,
    Stopping,
    Unavailable,
    Faulted
}

public sealed record TemperatureStatisticsSnapshot(
    double? Start,
    double? Current,
    double? Minimum,
    double? Maximum,
    double? Average,
    int Count);

public sealed record TemperatureHistorySample(
    DateTimeOffset Timestamp,
    double? CpuCelsius,
    double? GpuCelsius,
    double? CpuUsagePercent = null);

public sealed record TemperatureSessionSnapshot(
    TemperatureSessionState State,
    global::BilgisayarSaglikKontrol.TemperatureSnapshot? SensorSnapshot,
    double? CpuUsagePercent,
    TemperatureStatisticsSnapshot CpuStatistics,
    TemperatureStatisticsSnapshot GpuStatistics,
    int SampleCount,
    DateTimeOffset? SessionStartedAt,
    string? StatusMessage,
    string? ErrorMessage,
    bool IsElevatedSensorSource,
    bool PawnIoInstallRecommended,
    bool ElevationRecommended,
    string? CsvReportPath,
    string? SummaryReportPath,
    IReadOnlyList<TemperatureHistorySample> History)
{
    public bool IsRunning =>
        State is TemperatureSessionState.Previewing or
            TemperatureSessionState.Recording or
            TemperatureSessionState.Starting;

    public bool IsRecording => State == TemperatureSessionState.Recording;
}
