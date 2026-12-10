namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class LowFreeDiskSpaceRule : DiagnosticRule
{
    public LowFreeDiskSpaceRule() : base("storage.low-system-disk-free-space")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        long? freeBytes = context.Snapshot.SystemDiskFreeBytes;
        DiagnosticSeverity? freeSeverity =
            DiagnosticThresholds.GetSystemDiskFreeSpaceSeverity(freeBytes);
        DiagnosticSeverity? usageSeverity =
            DiagnosticThresholds.GetSystemDiskUsageSeverity(context.Snapshot.SystemDiskUsagePercent);

        if (!freeSeverity.HasValue ||
            (usageSeverity.HasValue && usageSeverity.Value >= freeSeverity.Value))
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        double freeGigabytes = freeBytes!.Value / 1_073_741_824D;
        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Sistem diskinde boş alan çok az",
                $"Sistem diskinde yalnızca {freeGigabytes:0.0} GB boş alan kaldı.",
                DiagnosticCategory.Storage,
                freeSeverity.Value,
                "Sistem diski boş alanı",
                $"{freeGigabytes:0.0} GB",
                "<10 GB uyarı, <5 GB yüksek, <3 GB kritik",
                null,
                "Geçici dosyaları temizleyin veya sistem diskinde yer açın.",
                "DashboardSnapshot / DiskMetricsService",
                $"Sistem diski boş alanı: {freeGigabytes:0.0} GB.",
                DiagnosticActionTarget.Disk));
    }
}
