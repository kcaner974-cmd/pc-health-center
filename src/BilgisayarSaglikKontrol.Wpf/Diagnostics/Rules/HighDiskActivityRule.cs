namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class HighDiskActivityRule : DiagnosticRule
{
    private static readonly TimeSpan ActivationDuration = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan RecoveryDuration = TimeSpan.FromSeconds(5);

    public HighDiskActivityRule() : base("storage.sustained-disk-activity")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        List<DiagnosticObservation> observations = context.MetricHistory
            .Where(sample => sample.DiskActivityPercent.HasValue)
            .Select(sample => new DiagnosticObservation(sample.Timestamp, sample.DiskActivityPercent!.Value))
            .ToList();
        ThresholdEvidence? high = DiagnosticSampleWindow.Evaluate(
            observations,
            context.EvaluatedAt,
            ActivationDuration,
            value => value > 95D,
            0.9D);
        if (high.HasValue)
        {
            return DiagnosticRuleEvaluation.Report(
                CreateFinding(
                    context,
                    "Disk aktivitesi uzun süredir çok yüksek",
                    "Disk aktivitesi kısa süreli bir Windows işlemi yerine uzun süre boyunca çok yüksek kaldı.",
                    DiagnosticCategory.Storage,
                    DiagnosticSeverity.Warning,
                    "Disk aktivitesi",
                    FormatPercent(context.Snapshot.DiskActivityPercent),
                    "20 saniyelik pencerenin %90'ı >%95",
                    high.Value.ObservedDuration,
                    "Disk kullanan uygulamaları ve devam eden dosya işlemlerini kontrol edin.",
                    "Dashboard disk activity history / Windows PDH",
                    DiagnosticSampleWindow.Describe(high.Value, ">%95 seviyesindeydi"),
                    DiagnosticActionTarget.Disk));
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
