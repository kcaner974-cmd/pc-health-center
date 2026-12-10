using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class GatewayFailureRule : ConsecutiveNetworkRule
{
    public GatewayFailureRule() : base("network.gateway-failure")
    {
    }

    protected override NetworkRuleObservation Classify(DiagnosticContext context) =>
        context.Snapshot.GatewayCheckState switch
        {
            NetworkCheckState.Success => NetworkRuleObservation.Success,
            NetworkCheckState.Failure or NetworkCheckState.Timeout => NetworkRuleObservation.Failure,
            _ => NetworkRuleObservation.Unknown
        };

    protected override DiagnosticResult CreateNetworkFinding(
        DiagnosticContext context,
        int consecutiveFailures,
        TimeSpan duration)
    {
        DashboardSnapshot snapshot = context.Snapshot;
        return CreateFinding(
            context,
            "Varsayılan ağ geçidine ulaşılamıyor",
            "Yerel ağ geçidi testi art arda başarısız oldu; bu durum yerel Wi-Fi/Ethernet bağlantısıyla ilişkili olabilir.",
            DiagnosticCategory.Network,
            DiagnosticSeverity.High,
            "Ağ geçidi erişimi",
            StateText(snapshot.GatewayCheckState),
            "Art arda 2 farklı NetworkSnapshot başarısızlığı",
            duration,
            "Wi-Fi/Ethernet bağlantısını, bağdaştırıcı durumunu ve varsayılan ağ geçidi erişimini kontrol edin.",
            "NetworkService cached NetworkSnapshot",
            $"Hedef: {snapshot.GatewayTarget ?? "--"}; Durum: {StateText(snapshot.GatewayCheckState)}; " +
            $"Ardışık hata: {consecutiveFailures}; Hata: {snapshot.GatewayError ?? "--"}",
            DiagnosticActionTarget.Network);
    }
}
