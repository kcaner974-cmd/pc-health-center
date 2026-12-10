using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class SecurityWarningRule : DiagnosticRule
{
    public SecurityWarningRule() : base("security.policy-status")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        SecurityStatusSnapshot? security = context.Snapshot.SecuritySnapshot;
        if (security?.DefenderRealtimeProtection == false ||
            security?.FirewallDomainEnabled == false ||
            security?.FirewallPrivateEnabled == false ||
            security?.FirewallPublicEnabled == false)
        {
            // Dedicated rules provide the accurate source and severity for these states.
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        string? status = context.Snapshot.SecurityStatus;
        if (string.IsNullOrWhiteSpace(status))
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        if (string.Equals(status, "İyi", StringComparison.Ordinal))
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        DiagnosticSeverity severity;
        string title;
        string description;
        if (string.Equals(status, "Dikkat", StringComparison.Ordinal))
        {
            severity = DiagnosticSeverity.Warning;
            title = "Güvenlik yapılandırması dikkat gerektiriyor";
            description = "Mevcut SecurityStatusPolicy güvenlik durumunu Dikkat olarak değerlendirdi.";
        }
        else if (string.Equals(status, "Kontrol Edilemedi", StringComparison.Ordinal))
        {
            severity = DiagnosticSeverity.Info;
            title = "Güvenlik durumu doğrulanamadı";
            description = "Mevcut SecurityStatusPolicy kullanılabilir verilerle kesin bir güvenlik durumu oluşturamadı.";
        }
        else
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                title,
                description,
                DiagnosticCategory.Security,
                severity,
                "SecurityStatusPolicy",
                status,
                "İyi: bulgu yok; Dikkat: Warning; Kontrol Edilemedi: Info",
                null,
                "Güncelleme Kontrolü ekranındaki güvenlik ayrıntılarını inceleyin.",
                "SecurityStatusPolicy / UpdateOverviewService cache",
                "Yeni bir güvenlik değerlendirme algoritması uygulanmadı; mevcut policy sonucu doğrudan kullanıldı.",
                DiagnosticActionTarget.Security));
    }
}
