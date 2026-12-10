namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

using BilgisayarSaglikKontrol.Wpf.Diagnostics;

public enum DashboardMetricSeverity
{
    Unavailable,
    NormalBlue,
    NormalGreen,
    Warning,
    High,
    Critical
}

public readonly record struct DashboardMetricState(
    string StatusText,
    DashboardMetricSeverity Severity);

public static class DashboardMetricStatusPolicy
{
    // CPU: 70'ten itibaren dikkat, 85'ten itibaren yüksek yük.
    private const double CpuWarningThreshold = 70D;
    private const double CpuHighThreshold = 85D;
    private const double CpuCriticalThreshold = 95D;

    // RAM: 75'ten itibaren dikkat, 90'dan itibaren kritik kullanım.
    private const double MemoryWarningThreshold = 75D;
    private const double MemoryCriticalThreshold = 90D;

    // Disk: 90 dikkat, 95 yüksek, 98 kritik doluluk başlangıcıdır.
    private const double DiskWarningThreshold = DiagnosticThresholds.DiskWarningPercent;
    private const double DiskHighThreshold = DiagnosticThresholds.DiskHighPercent;
    private const double DiskCriticalThreshold = DiagnosticThresholds.DiskCriticalPercent;

    public static DashboardMetricState EvaluateCpu(double? value)
    {
        if (!value.HasValue)
        {
            return Unavailable();
        }

        if (value.Value >= CpuCriticalThreshold)
        {
            return new DashboardMetricState(
                "Kritik",
                DashboardMetricSeverity.Critical);
        }

        if (value.Value >= CpuHighThreshold)
        {
            return new DashboardMetricState(
                "Yüksek",
                DashboardMetricSeverity.High);
        }

        return value.Value >= CpuWarningThreshold
            ? new DashboardMetricState("Dikkat", DashboardMetricSeverity.Warning)
            : new DashboardMetricState("Normal", DashboardMetricSeverity.NormalBlue);
    }

    public static DashboardMetricState EvaluateMemory(double? value) =>
        EvaluateCapacityMetric(
            value,
            MemoryWarningThreshold,
            MemoryCriticalThreshold);

    public static DashboardMetricState EvaluateDisk(double? value)
    {
        if (!value.HasValue)
        {
            return Unavailable();
        }

        if (value.Value >= DiskCriticalThreshold)
        {
            return new DashboardMetricState(
                "Kritik",
                DashboardMetricSeverity.Critical);
        }

        if (value.Value >= DiskHighThreshold)
        {
            return new DashboardMetricState(
                "Yüksek",
                DashboardMetricSeverity.High);
        }

        return value.Value >= DiskWarningThreshold
            ? new DashboardMetricState("Dikkat", DashboardMetricSeverity.Warning)
            : new DashboardMetricState("Normal", DashboardMetricSeverity.NormalGreen);
    }

    private static DashboardMetricState EvaluateCapacityMetric(
        double? value,
        double warningThreshold,
        double criticalThreshold)
    {
        if (!value.HasValue)
        {
            return Unavailable();
        }

        if (value.Value >= criticalThreshold)
        {
            return new DashboardMetricState(
                "Kritik",
                DashboardMetricSeverity.Critical);
        }

        return value.Value >= warningThreshold
            ? new DashboardMetricState("Dikkat", DashboardMetricSeverity.Warning)
            : new DashboardMetricState("Normal", DashboardMetricSeverity.NormalGreen);
    }

    private static DashboardMetricState Unavailable() =>
        new("--", DashboardMetricSeverity.Unavailable);
}
