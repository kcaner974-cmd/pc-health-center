namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class HighGpuTemperatureRule : TemperatureRuleBase
{
    private static readonly TimeSpan HighDuration = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CriticalDuration = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RecoveryDuration = TimeSpan.FromSeconds(5);

    public HighGpuTemperatureRule() : base("temperature.high-gpu")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        if (!context.Snapshot.GpuTemperatureCelsius.HasValue)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        List<DiagnosticObservation> observations = GetObservations(
            context,
            sample => sample.GpuTemperatureCelsius);
        ThresholdEvidence? critical = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            CriticalDuration,
            value => value >= DiagnosticThresholds.GpuTemperatureCriticalCelsius);
        if (critical.HasValue)
        {
            return ReportTemperature(
                context,
                critical.Value,
                "GPU",
                context.Snapshot.GpuTemperatureCelsius,
                DiagnosticSeverity.Critical,
                DiagnosticThresholds.GpuTemperatureCriticalCelsius,
                CriticalDuration);
        }

        ThresholdEvidence? high = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            HighDuration,
            value => value >= DiagnosticThresholds.GpuTemperatureHighCelsius);
        if (high.HasValue)
        {
            return ReportTemperature(
                context,
                high.Value,
                "GPU",
                context.Snapshot.GpuTemperatureCelsius,
                DiagnosticSeverity.High,
                DiagnosticThresholds.GpuTemperatureHighCelsius,
                HighDuration);
        }

        if (activeFinding is not null && DiagnosticSampleWindow.Evaluate(
                observations,
                context.EvaluatedAt,
                RecoveryDuration,
                value => value < 75D) is not null)
        {
            return DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.NoChange();
    }
}
