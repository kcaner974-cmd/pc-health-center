namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class PendingUpdateRestartRequiredRule : DiagnosticRule
{
    public PendingUpdateRestartRequiredRule() : base("update.pending-update-may-require-restart")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        if (context.Snapshot.PendingUpdateMayRequireRestart != true)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Bekleyen Windows güncellemesi yeniden başlatma gerektirebilir",
                "Windows Update Agent, bekleyen güncellemelerden en az birinin kurulumdan sonra yeniden başlatma isteyebileceğini bildirdi.",
                DiagnosticCategory.Update,
                DiagnosticSeverity.Warning,
                "Güncelleme yeniden başlatma bilgisi",
                "Gerekebilir",
                "Bekleyen güncelleme metadatası yeniden başlatma gerektirebilir",
                null,
                "Güncelleme kurulmadan önce çalışmanızı kaydedin; kurulumdan sonra yeniden başlatma gerekebilir.",
                "Windows Update Agent / IUpdate.RebootRequiredBeforeInstallation",
                "Bu, sistem genelinde şu anda yeniden başlatma bekliyor anlamına gelmez.",
                DiagnosticActionTarget.Updates));
    }
}
