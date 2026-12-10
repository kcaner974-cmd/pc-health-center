using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class InternetFailureRule : ConsecutiveNetworkRule
{
    public InternetFailureRule() : base("network.internet-failure")
    {
    }

    protected override NetworkRuleObservation Classify(DiagnosticContext context)
    {
        DashboardSnapshot snapshot = context.Snapshot;
        if (snapshot.InternetCheckState == NetworkCheckState.Success)
        {
            return NetworkRuleObservation.Success;
        }

        bool dependenciesAvailable = snapshot.GatewayCheckState == NetworkCheckState.Success &&
                                     snapshot.DnsCheckState == NetworkCheckState.Success;
        bool noAdapter = snapshot.NetworkAvailable == false;
        return snapshot.InternetCheckState is NetworkCheckState.Failure or NetworkCheckState.Timeout &&
               (dependenciesAvailable || noAdapter)
            ? NetworkRuleObservation.Failure
            : NetworkRuleObservation.Unknown;
    }

    protected override DiagnosticResult CreateNetworkFinding(
        DiagnosticContext context,
        int consecutiveFailures,
        TimeSpan duration)
    {
        DashboardSnapshot snapshot = context.Snapshot;
        bool noAdapter = snapshot.NetworkAvailable == false;
        return CreateFinding(
            context,
            noAdapter ? "Aktif ağ bağlantısı bulunamadı" : "İnternet erişimi doğrulanamadı",
            noAdapter
                ? "NetworkService kullanılabilir aktif bir ağ bağdaştırıcısı bulamadı."
                : "Gateway ve DNS testleri başarılı olmasına rağmen HTTPS internet testi art arda başarısız oldu.",
            DiagnosticCategory.Network,
            DiagnosticSeverity.High,
            "HTTPS internet erişimi",
            StateText(snapshot.InternetCheckState),
            "Art arda 2 farklı NetworkSnapshot başarısızlığı",
            duration,
            "Ağ bağlantısını ve internet servis sağlayıcısı erişimini kontrol edin.",
            "NetworkService cached NetworkSnapshot",
            $"Hedef: {snapshot.InternetTarget ?? "--"}; İnternet: {StateText(snapshot.InternetCheckState)}; " +
            $"DNS: {StateText(snapshot.DnsCheckState)}; Gateway: {StateText(snapshot.GatewayCheckState)}; " +
            $"Ardışık hata: {consecutiveFailures}; Hata: {snapshot.InternetError ?? "--"}",
            DiagnosticActionTarget.Network);
    }
}
