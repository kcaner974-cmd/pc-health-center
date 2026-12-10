using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class CorporateNetworkDiagnosticService : ICorporateNetworkDiagnosticService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CorporateNetworkSnapshot? _cached;
    private DateTimeOffset _expires;

    public async Task<CorporateNetworkSnapshot> GetSnapshotAsync(NetworkSnapshot network, bool forceRefresh = false, CancellationToken cancellationToken = default)
    {
        if (!forceRefresh && _cached is not null && DateTimeOffset.UtcNow < _expires) return _cached;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && _cached is not null && DateTimeOffset.UtcNow < _expires) return _cached;
            CorporateNetworkSnapshot snapshot = await CollectAsync(network, cancellationToken).ConfigureAwait(false);
            _cached = snapshot; _expires = DateTimeOffset.UtcNow + CacheDuration;
            return snapshot;
        }
        finally { _gate.Release(); }
    }

    private static async Task<CorporateNetworkSnapshot> CollectAsync(NetworkSnapshot network, CancellationToken cancellationToken)
    {
        (bool joined, string? domain) = await Task.Run(ReadDomain, cancellationToken).ConfigureAwait(false);
        (string? host, string? ip) = joined ? TryGetDomainController(domain) : (null, null);
        var latencyTasks = new List<Task<NetworkLatencyResult>>
        {
            ProbePingAsync("Gateway", network.DefaultGateway, cancellationToken),
            ProbePingAsync("Internet", "1.1.1.1", cancellationToken)
        };
        if (!string.IsNullOrWhiteSpace(host)) latencyTasks.Add(ProbePingAsync("Domain Controller", host, cancellationToken));
        NetworkLatencyResult[] latency = await Task.WhenAll(latencyTasks).ConfigureAwait(false);
        var ports = new List<CorporatePortResult>();
        if (!string.IsNullOrWhiteSpace(host))
            ports.AddRange(await Task.WhenAll(new[] { ("DNS",53), ("Kerberos",88), ("LDAP",389), ("SMB",445) }.Select(x => ProbePortAsync(x.Item1, host, x.Item2, cancellationToken))).ConfigureAwait(false));
        (bool? dhcp, string? server, DateTime? obtained, DateTime? expires) = await Task.Run(() => ReadDhcp(network.AdapterName), cancellationToken).ConfigureAwait(false);
        bool apipa = IPAddress.TryParse(network.LocalIPv4, out IPAddress? address) && address.ToString().StartsWith("169.254.", StringComparison.Ordinal);
        var seed = new CorporateNetworkSnapshot(joined, domain, host, ip, NetworkProfileKind.Unknown, dhcp, server, obtained, expires, apipa, latency, ports, [], DateTimeOffset.Now);
        return seed with { Diagnostics = NetworkDiagnosisEngine.Evaluate(network, seed) };
    }

    private static (bool, string?) ReadDomain()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT PartOfDomain, Domain FROM Win32_ComputerSystem");
            using ManagementObject? item = searcher.Get().Cast<ManagementObject>().FirstOrDefault();
            return (item?["PartOfDomain"] as bool? == true, item?["Domain"]?.ToString());
        }
        catch (Exception ex) { Trace.TraceWarning($"Domain bilgisi okunamadı: {ex.Message}"); return (false, null); }
    }

    private static (string?, string?) TryGetDomainController(string? domain)
    {
        if (string.IsNullOrWhiteSpace(domain)) return (null, null);
        IntPtr buffer = IntPtr.Zero;
        try
        {
            if (DsGetDcName(null, domain, IntPtr.Zero, null, 0, out buffer) != 0 || buffer == IntPtr.Zero) return (null, null);
            var info = Marshal.PtrToStructure<DomainControllerInfo>(buffer);
            return (info.DomainControllerName?.TrimStart('\\'), info.DomainControllerAddress?.TrimStart('\\'));
        }
        catch (Exception ex) { Trace.TraceWarning($"DC bulunamadı: {ex.Message}"); return (null, null); }
        finally { if (buffer != IntPtr.Zero) NetApiBufferFree(buffer); }
    }

    private static (bool?, string?, DateTime?, DateTime?) ReadDhcp(string? adapterName)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Description, DHCPEnabled, DHCPServer, DHCPLeaseObtained, DHCPLeaseExpires FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE");
            ManagementObject? item = searcher.Get().Cast<ManagementObject>().FirstOrDefault(x => string.Equals(x["Description"]?.ToString(), adapterName, StringComparison.OrdinalIgnoreCase)) ?? searcher.Get().Cast<ManagementObject>().FirstOrDefault();
            if (item is null) return (null, null, null, null);
            using (item) return (item["DHCPEnabled"] as bool?, item["DHCPServer"]?.ToString(), ToDate(item["DHCPLeaseObtained"]?.ToString()), ToDate(item["DHCPLeaseExpires"]?.ToString()));
        }
        catch (Exception ex) { Trace.TraceWarning($"DHCP ayrıntısı okunamadı: {ex.Message}"); return (null, null, null, null); }
    }
    private static DateTime? ToDate(string? value) { try { return string.IsNullOrWhiteSpace(value) ? null : ManagementDateTimeConverter.ToDateTime(value); } catch { return null; } }

    private static async Task<NetworkLatencyResult> ProbePingAsync(string name, string? target, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(target)) return new(name, target, CorporateNetworkState.Unavailable, null, 0, "Hedef bulunamadı.");
        var times = new List<long>();
        for (int i = 0; i < 5; i++)
        {
            ct.ThrowIfCancellationRequested();
            try { using var ping = new Ping(); PingReply r = await ping.SendPingAsync(target, 700).WaitAsync(ct).ConfigureAwait(false); if (r.Status == IPStatus.Success) times.Add(r.RoundtripTime); }
            catch (Exception ex) when (ex is PingException or SocketException or TimeoutException) { Trace.TraceInformation($"Ping başarısız: {name}"); }
        }
        double loss = NetworkDiagnosisEngine.PacketLoss(5, times.Count);
        return new(name, target, times.Count > 0 ? CorporateNetworkState.Pass : CorporateNetworkState.Fail, times.Count > 0 ? times.Average() : null, loss, times.Count > 0 ? null : "Ping yanıtı alınamadı.");
    }
    private static async Task<CorporatePortResult> ProbePortAsync(string name, string host, int port, CancellationToken ct)
    {
        try { using var client = new TcpClient(); await client.ConnectAsync(host, port, ct).AsTask().WaitAsync(TimeSpan.FromSeconds(1), ct).ConfigureAwait(false); return new(name, port, CorporateNetworkState.Pass, $"TCP {port} açık"); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is SocketException or TimeoutException or InvalidOperationException) { return new(name, port, CorporateNetworkState.Fail, $"TCP {port} erişilemedi"); }
    }

    [DllImport("Netapi32.dll", CharSet = CharSet.Unicode)] private static extern int DsGetDcName(string? computerName, string domainName, IntPtr domainGuid, string? siteName, int flags, out IntPtr domainControllerInfo);
    [DllImport("Netapi32.dll")] private static extern int NetApiBufferFree(IntPtr buffer);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct DomainControllerInfo { public string? DomainControllerName; public string? DomainControllerAddress; public int DomainControllerAddressType; public Guid DomainGuid; public string? DomainName; public string? DnsForestName; public int Flags; public string? DcSiteName; public string? ClientSiteName; }
}
