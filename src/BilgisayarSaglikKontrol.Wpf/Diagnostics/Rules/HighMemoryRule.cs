namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class HighMemoryRule : DiagnosticRule
{
    private static readonly TimeSpan WarningDuration = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan HighDuration = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan CriticalDuration = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RecoveryDuration = TimeSpan.FromSeconds(5);
    private const ulong VeryLowAvailableBytes = 512UL * 1024UL * 1024UL;

    public HighMemoryRule() : base("memory.high-usage")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        List<DiagnosticObservation> observations = context.MetricHistory
            .Where(sample => sample.MemoryPercent.HasValue)
            .Select(sample => new DiagnosticObservation(sample.Timestamp, sample.MemoryPercent!.Value))
            .ToList();

        ThresholdEvidence? critical = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            CriticalDuration,
            value => value > 95D);
        if (critical.HasValue &&
            context.Snapshot.MemoryAvailableBytes is < VeryLowAvailableBytes)
        {
            return Report(context, critical.Value, DiagnosticSeverity.Critical, ">%95 ve kullanılabilir RAM 512 MB altında", CriticalDuration);
        }

        ThresholdEvidence? high = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            HighDuration,
            value => value > 90D);
        if (high.HasValue)
        {
            return Report(context, high.Value, DiagnosticSeverity.High, ">%90", HighDuration);
        }

        ThresholdEvidence? warning = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            WarningDuration,
            value => value > 80D);
        if (warning.HasValue)
        {
            return Report(context, warning.Value, DiagnosticSeverity.Warning, ">%80", WarningDuration);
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

    private DiagnosticRuleEvaluation Report(
        DiagnosticContext context,
        ThresholdEvidence evidence,
        DiagnosticSeverity severity,
        string threshold,
        TimeSpan requiredDuration)
    {
        string available = context.Snapshot.MemoryAvailableBytes.HasValue
            ? $"Kullanılabilir RAM: {context.Snapshot.MemoryAvailableBytes.Value / 1_073_741_824D:0.0} GB"
            : "Kullanılabilir RAM okunamadı.";
        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Bellek kullanımı uzun süredir yüksek",
                $"RAM kullanımı son ölçümlerin büyük bölümünde {threshold} seviyesinde kaldı.",
                DiagnosticCategory.Memory,
                severity,
                "RAM kullanımı",
                FormatPercent(context.Snapshot.MemoryUsagePercent),
                $"En az {requiredDuration.TotalSeconds:0} saniyelik pencerenin %80'i {threshold}",
                evidence.ObservedDuration,
            "En çok bellek kullanan uygulamaları kontrol edin.",
            "Dashboard RAM history / MemoryMetricsService",
            $"{DiagnosticSampleWindow.Describe(evidence, $"{threshold} seviyesindeydi")} {available}",
            DiagnosticActionTarget.Memory));
    }
}
