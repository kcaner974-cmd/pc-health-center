namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

using BilgisayarSaglikKontrol.Wpf.Diagnostics;

public enum TemperatureSeverity
{
    Unknown,
    Normal,
    Warning,
    High,
    Critical
}

public sealed record TemperatureState(
    string StatusText,
    TemperatureSeverity Severity);

public static class TemperatureThresholdPolicy
{
    public static TemperatureState EvaluateCpu(double? celsius) =>
        celsius switch
        {
            null => new TemperatureState("--", TemperatureSeverity.Unknown),
            < 70D => new TemperatureState("Normal", TemperatureSeverity.Normal),
            < DiagnosticThresholds.CpuTemperatureHighCelsius => new TemperatureState("Dikkat", TemperatureSeverity.Warning),
            < DiagnosticThresholds.CpuTemperatureCriticalCelsius => new TemperatureState("Yüksek", TemperatureSeverity.High),
            _ => new TemperatureState("Kritik", TemperatureSeverity.Critical)
        };

    public static TemperatureState EvaluateGpu(double? celsius) =>
        celsius switch
        {
            null => new TemperatureState("--", TemperatureSeverity.Unknown),
            < 70D => new TemperatureState("Normal", TemperatureSeverity.Normal),
            < DiagnosticThresholds.GpuTemperatureHighCelsius => new TemperatureState("Dikkat", TemperatureSeverity.Warning),
            < DiagnosticThresholds.GpuTemperatureCriticalCelsius => new TemperatureState("Yüksek", TemperatureSeverity.High),
            _ => new TemperatureState("Kritik", TemperatureSeverity.Critical)
        };
}
