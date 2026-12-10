namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class LowDiskSpaceRule : DiagnosticRule
{
    public LowDiskSpaceRule() : base("storage.low-system-disk-space")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        double? usage = context.Snapshot.SystemDiskUsagePercent;
        DiagnosticSeverity? freeSpaceSeverity =
            DiagnosticThresholds.GetSystemDiskFreeSpaceSeverity(context.Snapshot.SystemDiskFreeBytes);
        if (!usage.HasValue)
        {
            return freeSpaceSeverity.HasValue && activeFinding is not null
                ? DiagnosticRuleEvaluation.Resolve()
                : DiagnosticRuleEvaluation.NoChange();
        }

        DiagnosticSeverity? usageSeverity =
            DiagnosticThresholds.GetSystemDiskUsageSeverity(usage);

        // Free-space rule owns the finding when it represents a more urgent condition.
        if (freeSpaceSeverity.HasValue &&
            (!usageSeverity.HasValue || freeSpaceSeverity.Value > usageSeverity.Value))
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        if (activeFinding is not null && usage.Value < DiagnosticThresholds.DiskRecoveryPercent)
        {
            return DiagnosticRuleEvaluation.Resolve();
        }

        if (!usageSeverity.HasValue)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        string freeSpace = context.Snapshot.SystemDiskFreeBytes is >= 0
            ? $"{context.Snapshot.SystemDiskFreeBytes.Value / 1_073_741_824D:0.0} GB boş"
            : "boş alan okunamadı";
        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                usageSeverity == DiagnosticSeverity.Warning
                    ? "Sistem diski doluluk seviyesi yükseliyor"
                    : "Sistem diskinde boş alan azaldı",
                $"Sistem diski %{usage.Value:0.0} dolu ve {freeSpace}.",
                DiagnosticCategory.Storage,
                usageSeverity.Value,
                "Sistem diski doluluğu",
                FormatPercent(usage),
                $"%{DiagnosticThresholds.DiskWarningPercent:0} uyarı, " +
                $"%{DiagnosticThresholds.DiskHighPercent:0} yüksek, " +
                $"%{DiagnosticThresholds.DiskCriticalPercent:0} kritik",
                null,
                "Geçici dosyaları ve gereksiz dosyaları temizleyerek sistem diskinde boş alan açın.",
                "DashboardSnapshot / DiskMetricsService",
                $"Sistem diski: %{usage.Value:0.0} dolu; {freeSpace}.",
                DiagnosticActionTarget.Disk));
}
}
