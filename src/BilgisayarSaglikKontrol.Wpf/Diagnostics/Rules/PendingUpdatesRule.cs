using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class PendingUpdatesRule : DiagnosticRule
{
    public PendingUpdatesRule() : base("update.pending-windows-updates")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        if (context.Snapshot.UpdateStatus != WindowsUpdateQueryState.Succeeded ||
            !context.Snapshot.PendingUpdateCount.HasValue)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        int count = context.Snapshot.PendingUpdateCount.Value;
        if (count == 0)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Windows güncellemeleri bekliyor",
                $"Windows Update Agent {count} uygulanabilir güncelleme bildirdi.",
                DiagnosticCategory.Update,
                count >= 5 ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info,
                "Bekleyen Windows güncellemesi",
                count.ToString(),
                "1+ bilgi, 5+ uyarı",
                null,
                "Windows Update ekranından bekleyen güncellemeleri inceleyin.",
                "UpdateOverviewService / Windows Update Agent cache",
                $"Bekleyen WUA güncelleme sayısı: {count}. Bu sonuç BIOS veya ekran kartı sürücüsü durumunu ifade etmez.",
                DiagnosticActionTarget.Updates));
    }
}
