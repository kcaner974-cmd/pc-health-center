using System.Net;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

internal static class NetworkDiagnosisEngine
{
    internal static double PacketLoss(int sent, int received) => sent <= 0 ? 100 : Math.Clamp((sent - received) * 100D / sent, 0, 100);

    internal static IReadOnlyList<NetworkDiagnosticResult> Evaluate(NetworkSnapshot network, CorporateNetworkSnapshot corporate)
    {
        var output = new List<NetworkDiagnosticResult>();
        NetworkLatencyResult? gateway = corporate.LatencyTests.FirstOrDefault(x => x.Name == "Gateway");
        NetworkLatencyResult? internet = corporate.LatencyTests.FirstOrDefault(x => x.Name == "Internet");
        NetworkLatencyResult? dc = corporate.LatencyTests.FirstOrDefault(x => x.Name == "Domain Controller");
        bool domainDnsFailed = corporate.IsDomainJoined && string.IsNullOrWhiteSpace(corporate.DomainControllerIp);
        bool smbFailed = corporate.ServiceChecks.Any(x => x.Port == 445 && x.State == CorporateNetworkState.Fail);
        if (corporate.IsApipa)
            output.Add(Critical("DHCP adresi alınamadı", "DHCP sunucusundan geçerli IP alınamadı.", "APIPA (169.254.x.x) adresi kullanılıyor olabilir.", "Kablo/Wi-Fi bağlantısını ve DHCP hizmetini kontrol edin."));
        else if (gateway?.State == CorporateNetworkState.Fail)
            output.Add(Critical("Gateway erişilemiyor", "Yerel ağ veya gateway bağlantısında problem olabilir.", "Varsayılan ağ geçidi yanıt vermiyor.", "Ağ bağlantısını ve gateway cihazını kontrol edin."));
        else if (gateway?.State == CorporateNetworkState.Pass && internet?.State == CorporateNetworkState.Fail)
            output.Add(Warning("İnternet çıkışı başarısız", "Yerel ağ çalışıyor ancak internet çıkışı başarısız.", "Proxy, firewall veya WAN bağlantısı etkilenmiş olabilir.", "Kurumsal çıkış ve proxy ayarlarını kontrol edin."));
        if (internet?.State == CorporateNetworkState.Pass && domainDnsFailed)
            output.Add(Warning("Kurumsal DNS çözümlenemedi", "Genel internet erişimi var ancak kurumsal DNS/domain çözümlemesi başarısız.", "DNS sunucusu veya domain kaydı erişilemiyor.", "DNS sunucularını ve domain DNS kayıtlarını kontrol edin."));
        if (dc?.State == CorporateNetworkState.Pass && smbFailed)
            output.Add(Warning("SMB servisine erişilemiyor", "Domain Controller erişilebilir ancak SMB servisine bağlantı kurulamıyor.", "445 numaralı port firewall tarafından engellenmiş olabilir.", "DC firewall ve SMB hizmetini kontrol edin."));
        if (corporate.IsDomainJoined && network.DnsServers.Any(IsPublicDns))
            output.Add(Warning("Public DNS kullanımı", "Domain üyesi bilgisayar kurumsal DNS yerine public DNS kullanıyor olabilir.", "8.8.8.8 veya 1.1.1.1 gibi public DNS tespit edildi.", "Ağ bağdaştırıcısındaki DNS ayarlarını kurumsal DNS'e döndürün."));
        if (corporate.IsDomainJoined && corporate.Profile == NetworkProfileKind.Public)
            output.Add(Warning("Ağ profili Public", "Domain ağı doğru algılanmıyor olabilir.", "Domain üyesi cihaz Public ağ profilinde.", "NLA, DNS ve domain erişimini kontrol edin."));
        return output;
    }

    private static bool IsPublicDns(string value) => value is "8.8.8.8" or "8.8.4.4" or "1.1.1.1" or "1.0.0.1";
    private static NetworkDiagnosticResult Critical(string t, string d, string c, string a) => new(NetworkDiagnosticSeverity.Critical, t, d, c, a);
    private static NetworkDiagnosticResult Warning(string t, string d, string c, string a) => new(NetworkDiagnosticSeverity.Warning, t, d, c, a);
}
