namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class HighCpuTemperatureRule : TemperatureRuleBase
{
    private static readonly TimeSpan HighDuration = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CriticalDuration = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RecoveryDuration = TimeSpan.FromSeconds(5);

    public HighCpuTemperatureRule() : base("temperature.high-cpu")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        if (!context.Snapshot.CpuTemperatureCelsius.HasValue)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        List<DiagnosticObservation> observations = GetObservations(
            context,
            sample => sample.CpuTemperatureCelsius);
        ThresholdEvidence? critical = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            CriticalDuration,
            value => value >= DiagnosticThresholds.CpuTemperatureCriticalCelsius);
        if (critical.HasValue)
        {
            return ReportTemperature(
                context,
                critical.Value,
                "CPU",
                context.Snapshot.CpuTemperatureCelsius,
                DiagnosticSeverity.Critical,
                DiagnosticThresholds.CpuTemperatureCriticalCelsius,
                CriticalDuration);
        }

        ThresholdEvidence? high = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            HighDuration,
            value => value >= DiagnosticThresholds.CpuTemperatureHighCelsius);
        if (high.HasValue)
        {
            return ReportTemperature(
                context,
                high.Value,
                "CPU",
                context.Snapshot.CpuTemperatureCelsius,
                DiagnosticSeverity.High,
                DiagnosticThresholds.CpuTemperatureHighCelsius,
                HighDuration);
        }

        if (activeFinding is not null && DiagnosticSampleWindow.Evaluate(
                observations,
                context.EvaluatedAt,
                RecoveryDuration,
                value => value < 80D) is not null)
        {
            return DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.NoChange();
    }
}
