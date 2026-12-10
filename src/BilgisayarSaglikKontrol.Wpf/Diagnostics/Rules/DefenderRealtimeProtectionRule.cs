namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class DefenderRealtimeProtectionRule : DiagnosticRule
{
    public DefenderRealtimeProtectionRule() : base("security.defender-realtime-protection-disabled")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        bool? enabled = context.Snapshot.SecuritySnapshot?.DefenderRealtimeProtection;
        if (enabled != false)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Microsoft Defender gerçek zamanlı koruması kapalı",
                "Windows, Microsoft Defender gerçek zamanlı korumasının kapalı olduğunu bildirdi.",
                DiagnosticCategory.Security,
                DiagnosticSeverity.Critical,
                "Defender gerçek zamanlı koruma",
                "Kapalı",
                "Koruma etkin olmalı",
                null,
                "Windows Güvenliği'nden gerçek zamanlı korumayı yeniden etkinleştirin.",
                "SecurityStatusService / MSFT_MpComputerStatus",
                null,
                DiagnosticActionTarget.Security));
    }
}
