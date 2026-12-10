using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class WindowsUpdateScanFailureRule : DiagnosticRule
{
    public WindowsUpdateScanFailureRule() : base("update.windows-update-scan-failed")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        WindowsUpdateQueryState? state = context.Snapshot.UpdateStatus;
        if (state != WindowsUpdateQueryState.Failed)
        {
            return state == WindowsUpdateQueryState.Succeeded && activeFinding is not null
                ? DiagnosticRuleEvaluation.Resolve()
                : DiagnosticRuleEvaluation.NoChange();
        }

        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Windows güncelleme denetimi tamamlanamadı",
                "Windows Update şu anda güncelleme listesini doğrulayamadı. Bağlantınızı kontrol edip daha sonra yeniden deneyin.",
                DiagnosticCategory.Update,
                DiagnosticSeverity.Warning,
                "Windows Update denetimi",
                "Tamamlanamadı",
                "Başarılı güncelleme denetimi",
                null,
                "Güncelleme Kontrolü ekranından denetimi yeniden başlatın.",
                "UpdateOverviewService / Windows Update Agent cache",
                "Ham Windows Update/COM hata ayrıntıları kullanıcıya gösterilmez.",
                DiagnosticActionTarget.Updates));
    }
}
