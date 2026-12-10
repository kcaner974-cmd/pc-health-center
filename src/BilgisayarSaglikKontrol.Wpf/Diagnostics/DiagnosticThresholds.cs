namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public static class DiagnosticThresholds
{
    public const double DiskWarningPercent = 90D;
    public const double DiskHighPercent = 95D;
    public const double DiskCriticalPercent = 98D;
    public const double DiskRecoveryPercent = 88D;
    public const long DiskFreeSpaceWarningBytes = 10L * 1_073_741_824L;
    public const long DiskFreeSpaceHighBytes = 5L * 1_073_741_824L;
    public const long DiskFreeSpaceCriticalBytes = 3L * 1_073_741_824L;
    public static readonly TimeSpan DefenderSignatureWarningAge = TimeSpan.FromDays(7);
    public static readonly TimeSpan DefenderSignatureHighAge = TimeSpan.FromDays(14);
    public const double CpuTemperatureHighCelsius = 85D;
    public const double CpuTemperatureCriticalCelsius = 95D;
    public const double GpuTemperatureHighCelsius = 80D;
    public const double GpuTemperatureCriticalCelsius = 90D;

    public static DiagnosticSeverity? GetSystemDiskUsageSeverity(double? usagePercent) =>
        usagePercent switch
        {
            >= DiskCriticalPercent => DiagnosticSeverity.Critical,
            >= DiskHighPercent => DiagnosticSeverity.High,
            >= DiskWarningPercent => DiagnosticSeverity.Warning,
            _ => null
        };

    public static DiagnosticSeverity? GetSystemDiskFreeSpaceSeverity(long? freeBytes) =>
        freeBytes switch
        {
            < DiskFreeSpaceCriticalBytes => DiagnosticSeverity.Critical,
            < DiskFreeSpaceHighBytes => DiagnosticSeverity.High,
            < DiskFreeSpaceWarningBytes => DiagnosticSeverity.Warning,
            _ => null
        };
}
