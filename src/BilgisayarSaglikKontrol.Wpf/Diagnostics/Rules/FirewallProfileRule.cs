using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class FirewallProfileRule : DiagnosticRule
{
    public FirewallProfileRule() : base("security.firewall-profile-disabled")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        SecurityStatusSnapshot? security = context.Snapshot.SecuritySnapshot;
        string[] disabledProfiles =
        [
            ..(security?.FirewallDomainEnabled == false ? new[] { "Etki alanı" } : []),
            ..(security?.FirewallPrivateEnabled == false ? new[] { "Özel" } : []),
            ..(security?.FirewallPublicEnabled == false ? new[] { "Genel" } : [])
        ];

        if (disabledProfiles.Length == 0)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        string profiles = string.Join(", ", disabledProfiles);
        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Windows Güvenlik Duvarı profili kapalı",
                $"{profiles} güvenlik duvarı profili kapalı görünüyor.",
                DiagnosticCategory.Security,
                DiagnosticSeverity.Warning,
                "Windows Güvenlik Duvarı",
                profiles,
                "Gerekli profil etkin olmalı",
                null,
                "Windows Güvenliği'nden ilgili güvenlik duvarı profilini etkinleştirin.",
                "SecurityStatusService / HNetCfg.FwPolicy2",
                "Etkin ağ profili ayrıca belirlenmediği için bulgu Warning seviyesindedir.",
                DiagnosticActionTarget.Security));
    }
}
