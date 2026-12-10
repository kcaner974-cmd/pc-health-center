using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public enum SecurityEvaluationLevel
{
    Good,
    Warning,
    Unavailable
}

public sealed record SecurityEvaluation(
    SecurityEvaluationLevel Level,
    string StatusText);

public static class SecurityStatusPolicy
{
    public static SecurityEvaluation Evaluate(SecurityStatusSnapshot snapshot)
    {
        bool antivirusWarning = snapshot.AntivirusHealth is
            SecurityProviderHealth.Poor or SecurityProviderHealth.Snooze;
        bool antivirusGood = snapshot.AntivirusHealth ==
                                 SecurityProviderHealth.Good ||
                             snapshot.DefenderRealtimeProtection == true;
        bool firewallWarning = snapshot.FirewallDomainEnabled == false ||
                               snapshot.FirewallPrivateEnabled == false ||
                               snapshot.FirewallPublicEnabled == false;
        bool securityUpdateWarning = snapshot.PendingSecurityUpdateCount > 0;

        if (antivirusWarning || firewallWarning || securityUpdateWarning)
        {
            return new SecurityEvaluation(
                SecurityEvaluationLevel.Warning,
                "Dikkat");
        }

        bool allFirewallProfilesKnownAndEnabled =
            snapshot.FirewallDomainEnabled == true &&
            snapshot.FirewallPrivateEnabled == true &&
            snapshot.FirewallPublicEnabled == true;
        if (antivirusGood &&
            allFirewallProfilesKnownAndEnabled &&
            snapshot.PendingSecurityUpdateCount == 0)
        {
            return new SecurityEvaluation(
                SecurityEvaluationLevel.Good,
                "İyi");
        }

        return new SecurityEvaluation(
            SecurityEvaluationLevel.Unavailable,
            "Kontrol Edilemedi");
    }
}
