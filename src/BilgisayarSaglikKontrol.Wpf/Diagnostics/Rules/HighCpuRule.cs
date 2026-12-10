using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class HighCpuRule : DiagnosticRule
{
    private static readonly TimeSpan WarningDuration = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan HighDuration = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RecoveryDuration = TimeSpan.FromSeconds(5);

    public HighCpuRule() : base("performance.high-cpu")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        List<DiagnosticObservation> observations = context.MetricHistory
            .Where(sample => sample.CpuPercent.HasValue)
            .Select(sample => new DiagnosticObservation(sample.Timestamp, sample.CpuPercent!.Value))
            .ToList();

        ThresholdEvidence? high = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            HighDuration,
            value => value > 95D);
        if (high.HasValue)
        {
            return Report(context, high.Value, DiagnosticSeverity.High, ">%95", HighDuration);
        }

        ThresholdEvidence? warning = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            WarningDuration,
            value => value > 90D);
        if (warning.HasValue)
        {
            return Report(context, warning.Value, DiagnosticSeverity.Warning, ">%90", WarningDuration);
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

    private DiagnosticRuleEvaluation Report(
        DiagnosticContext context,
        ThresholdEvidence evidence,
        DiagnosticSeverity severity,
        string threshold,
        TimeSpan requiredDuration) => DiagnosticRuleEvaluation.Report(
        CreateFinding(
            context,
            "CPU kullanımı uzun süredir yüksek",
            $"CPU kullanımı kısa bir sıçrama yerine son ölçümlerin büyük bölümünde {threshold} seviyesinde kaldı.",
            DiagnosticCategory.Performance,
            severity,
            "CPU kullanımı",
            FormatPercent(context.Snapshot.CpuUsagePercent),
            $"En az {requiredDuration.TotalSeconds:0} saniyelik pencerenin %80'i {threshold}",
            evidence.ObservedDuration,
            "Kaynak kullanan işlemleri kontrol edin ve gereksiz uygulamaları kapatın.",
            "Dashboard CPU history / CpuPerformanceService",
            DiagnosticSampleWindow.Describe(evidence, $"{threshold} seviyesindeydi")));
}
