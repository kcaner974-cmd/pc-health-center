using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class DnsFailureRule : ConsecutiveNetworkRule
{
    public DnsFailureRule() : base("network.dns-failure")
    {
    }

    protected override NetworkRuleObservation Classify(DiagnosticContext context)
    {
        DashboardSnapshot snapshot = context.Snapshot;
        if (snapshot.DnsCheckState == NetworkCheckState.Success)
        {
            return NetworkRuleObservation.Success;
        }
        if (snapshot.GatewayCheckState == NetworkCheckState.Success &&
            snapshot.DnsCheckState is NetworkCheckState.Failure or NetworkCheckState.Timeout)
        {
            return NetworkRuleObservation.Failure;
        }
        return NetworkRuleObservation.Unknown;
    }

    protected override DiagnosticResult CreateNetworkFinding(
        DiagnosticContext context,
        int consecutiveFailures,
        TimeSpan duration)
    {
        DashboardSnapshot snapshot = context.Snapshot;
        return CreateFinding(
            context,
            "DNS çözümleme sorunu",
            "Varsayılan ağ geçidine erişilebildi ancak DNS çözümleme testi art arda başarısız oldu.",
            DiagnosticCategory.Network,
            DiagnosticSeverity.Warning,
            "DNS çözümleme",
            StateText(snapshot.DnsCheckState),
            "Art arda 2 farklı NetworkSnapshot başarısızlığı",
            duration,
            "DNS sunucusu ve ağ bağdaştırıcısı ayarlarını kontrol edin.",
            "NetworkService cached NetworkSnapshot",
            $"Hedef: {snapshot.DnsTarget ?? "--"}; DNS: {StateText(snapshot.DnsCheckState)}; " +
            $"Gateway: {StateText(snapshot.GatewayCheckState)}; Ardışık hata: {consecutiveFailures}; " +
            $"Hata: {snapshot.DnsError ?? "--"}",
            DiagnosticActionTarget.Network);
    }
}
