using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class NetworkService : INetworkService
{
    private const string DnsTestHost = "www.microsoft.com";
    private const string PingTestTarget = "1.1.1.1";
    private static readonly Uri InternetTestUri = new(
        "https://www.microsoft.com/");
    private static readonly Uri PublicIpUri = new("https://api.ipify.org");
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan PublicIpTimeout = TimeSpan.FromSeconds(6);
    private const int GatewayPingTimeoutMilliseconds = 2500;
    private const int InternetPingTimeoutMilliseconds = 3000;
    private static readonly HttpClient HttpClient = CreateHttpClient();

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private NetworkSnapshot? _cachedSnapshot;
    private DateTimeOffset _cacheExpiresAt;

    public async Task<NetworkSnapshot> GetSnapshotAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (!forceRefresh && _cachedSnapshot is not null && now < _cacheExpiresAt)
        {
            return _cachedSnapshot;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            now = DateTimeOffset.UtcNow;
            if (!forceRefresh && _cachedSnapshot is not null && now < _cacheExpiresAt)
            {
                return _cachedSnapshot;
            }

            NetworkSnapshot snapshot = await CreateSnapshotAsync(cancellationToken)
                .ConfigureAwait(false);
            _cachedSnapshot = snapshot;
            _cacheExpiresAt = now + CacheDuration;
            return snapshot;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task<NetworkSnapshot> CreateSnapshotAsync(
        CancellationToken cancellationToken)
    {
        AdapterCandidate? adapter = await Task.Run(
                SelectActiveAdapter,
                cancellationToken)
            .ConfigureAwait(false);

        AdapterConfiguration adapterConfiguration = adapter is null
            ? new AdapterConfiguration(null, [])
            : await ReadAdapterConfigurationSafelyAsync(adapter, cancellationToken)
                .ConfigureAwait(false);
        string[] dnsServers = adapter?.DnsServers
            .Select(address => address.ToString())
            .ToArray() ?? [];
        if (dnsServers.Length == 0)
        {
            dnsServers = adapterConfiguration.DnsServers.ToArray();
        }

        string? gateway = adapter?.GatewayAddress?.ToString();
        Task<NetworkCheckResult> gatewayTask = TestGatewayAsync(
            gateway,
            cancellationToken);
        Task<NetworkCheckResult> dnsTask = TestDnsAsync(cancellationToken);
        Task<NetworkCheckResult> internetTask = TestInternetAsync(cancellationToken);
        Task<NetworkCheckResult> pingTask = TestPingAsync(cancellationToken);
        Task<string?> publicIpTask = GetPublicIpAddressAsync(cancellationToken);

        await Task.WhenAll(gatewayTask, dnsTask, internetTask, pingTask)
            .ConfigureAwait(false);

        NetworkCheckResult gatewayCheck = await gatewayTask.ConfigureAwait(false);
        NetworkCheckResult dnsCheck = await dnsTask.ConfigureAwait(false);
        NetworkCheckResult internetCheck = await internetTask.ConfigureAwait(false);
        NetworkCheckResult pingCheck = await pingTask.ConfigureAwait(false);
        string? publicIpAddress = await publicIpTask.ConfigureAwait(false);

        return new NetworkSnapshot(
            adapter is not null,
            adapter is null ? null : GetConnectionType(adapter.NetworkInterface),
            adapter?.NetworkInterface.Name,
            adapter?.NetworkInterface.Description,
            adapter?.IPv4Address.ToString(),
            adapter?.SubnetMask?.ToString(),
            gateway,
            dnsServers,
            adapter is null ? null : FormatMacAddress(adapter.NetworkInterface),
            GetLinkSpeedMbps(adapter?.NetworkInterface),
            adapterConfiguration.DhcpEnabled,
            adapter?.HasIPv6 ?? false,
            publicIpAddress,
            gatewayCheck,
            dnsCheck,
            internetCheck,
            pingCheck,
            DateTimeOffset.Now);
    }

    private static AdapterCandidate? SelectActiveAdapter()
    {
        List<AdapterCandidate> candidates = [];
        foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up ||
                networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            try
            {
                IPInterfaceProperties properties = networkInterface.GetIPProperties();
                UnicastIPAddressInformation? ipv4 = properties.UnicastAddresses
                    .FirstOrDefault(address => IsUsableIPv4(address.Address));
                if (ipv4 is null)
                {
                    continue;
                }

                IPAddress? gateway = properties.GatewayAddresses
                    .Select(entry => entry.Address)
                    .FirstOrDefault(IsUsableIPv4);
                IPAddress[] dnsServers = properties.DnsAddresses
                    .Where(address => !address.Equals(IPAddress.Any) &&
                                      !address.Equals(IPAddress.IPv6Any))
                    .Distinct()
                    .ToArray();

                candidates.Add(new AdapterCandidate(
                    networkInterface,
                    ipv4.Address,
                    ipv4.IPv4Mask,
                    gateway,
                    dnsServers,
                    properties.UnicastAddresses.Any(address =>
                        address.Address.AddressFamily == AddressFamily.InterNetworkV6 &&
                        !IPAddress.IsLoopback(address.Address)),
                    IsLikelyVirtual(networkInterface)));
            }
            catch (NetworkInformationException)
            {
                // Bir bağdaştırıcının okunamaması diğer adayları etkilemez.
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        IPAddress? routedAddress = FindRoutedLocalIPv4();
        AdapterCandidate? routedCandidate = candidates.FirstOrDefault(candidate =>
            routedAddress is not null && candidate.IPv4Address.Equals(routedAddress));
        if (routedCandidate is not null)
        {
            return routedCandidate;
        }

        return candidates
            .OrderByDescending(candidate => candidate.GatewayAddress is not null)
            .ThenBy(candidate => candidate.IsLikelyVirtual)
            .ThenByDescending(candidate => IsPhysicalInternetType(candidate.NetworkInterface))
            .ThenByDescending(candidate => candidate.NetworkInterface.Speed)
            .First();
    }

    private static IPAddress? FindRoutedLocalIPv4()
    {
        try
        {
            using var socket = new Socket(
                AddressFamily.InterNetwork,
                SocketType.Dgram,
                ProtocolType.Udp);
            socket.Connect(PingTestTarget, 53);
            return (socket.LocalEndPoint as IPEndPoint)?.Address;
        }
        catch (SocketException)
        {
            return null;
        }
    }

    private static async Task<AdapterConfiguration> ReadAdapterConfigurationSafelyAsync(
        AdapterCandidate adapter,
        CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(
                    () => ReadAdapterConfiguration(adapter),
                    cancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(4), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Trace.TraceWarning($"DHCP durumu okunamadı: {exception.Message}");
            return new AdapterConfiguration(null, []);
        }
    }

    private static AdapterConfiguration ReadAdapterConfiguration(
        AdapterCandidate adapter)
    {
        var options = new ConnectionOptions { Timeout = TimeSpan.FromSeconds(3) };
        var scope = new ManagementScope(@"\\.\root\cimv2", options);
        scope.Connect();
        var enumerationOptions = new System.Management.EnumerationOptions
        {
            ReturnImmediately = true,
            Rewindable = false,
            Timeout = TimeSpan.FromSeconds(3)
        };
        using var searcher = new ManagementObjectSearcher(
            scope,
            new ObjectQuery(
                "SELECT SettingID, MACAddress, DHCPEnabled, DNSServerSearchOrder " +
                "FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE"),
            enumerationOptions);

        string adapterMac = NormalizeMacAddress(
            adapter.NetworkInterface.GetPhysicalAddress().ToString());
        using ManagementObjectCollection items = searcher.Get();
        foreach (ManagementObject item in items.Cast<ManagementObject>())
        {
            using (item)
            {
                string settingId = item["SettingID"]?.ToString() ?? string.Empty;
                string itemMac = NormalizeMacAddress(item["MACAddress"]?.ToString());
                if (!settingId.Equals(adapter.NetworkInterface.Id, StringComparison.OrdinalIgnoreCase) &&
                    (adapterMac.Length == 0 || !adapterMac.Equals(itemMac, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                string[] dnsServers = item["DNSServerSearchOrder"] as string[] ?? [];
                return new AdapterConfiguration(
                    item["DHCPEnabled"] as bool?,
                    dnsServers
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray());
            }
        }

        return new AdapterConfiguration(null, []);
    }

    private static async Task<NetworkCheckResult> TestGatewayAsync(
        string? gateway,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(gateway))
        {
            return Failure(
                "Gateway Testi",
                null,
                "Varsayılan ağ geçidi bulunamadı.");
        }

        return await RunPingCheckAsync(
                "Gateway Testi",
                gateway,
                GatewayPingTimeoutMilliseconds,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<NetworkCheckResult> TestDnsAsync(
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);
            timeout.CancelAfter(DnsTimeout);
            IPAddress[] addresses = await Dns
                .GetHostAddressesAsync(DnsTestHost, timeout.Token)
                .ConfigureAwait(false);
            stopwatch.Stop();
            return addresses.Length > 0
                ? Success("DNS Çözümleme", DnsTestHost, stopwatch.Elapsed)
                : Failure(
                    "DNS Çözümleme",
                    DnsTestHost,
                    "Hostname için IP adresi döndürülmedi.",
                    stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (
            !cancellationToken.IsCancellationRequested)
        {
            return Timeout("DNS Çözümleme", DnsTestHost, stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is SocketException or InvalidOperationException)
        {
            return Failure(
                "DNS Çözümleme",
                DnsTestHost,
                "DNS adı çözümlenemedi.",
                stopwatch.Elapsed);
        }
    }

    private static async Task<NetworkCheckResult> TestInternetAsync(
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);
            timeout.CancelAfter(HttpTimeout);
            using HttpResponseMessage response = await HttpClient.GetAsync(
                    InternetTestUri,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            stopwatch.Stop();
            return Success(
                "İnternet Erişimi",
                InternetTestUri.Host,
                stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (
            !cancellationToken.IsCancellationRequested)
        {
            return Timeout(
                "İnternet Erişimi",
                InternetTestUri.Host,
                stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return Failure(
                "İnternet Erişimi",
                InternetTestUri.Host,
                "HTTPS bağlantısı kurulamadı.",
                stopwatch.Elapsed);
        }
    }

    private static Task<NetworkCheckResult> TestPingAsync(
        CancellationToken cancellationToken) =>
        RunPingCheckAsync(
            "Ping Testi",
            PingTestTarget,
            InternetPingTimeoutMilliseconds,
            cancellationToken);

    private static async Task<NetworkCheckResult> RunPingCheckAsync(
        string testType,
        string target,
        int timeoutMilliseconds,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var ping = new Ping();
            PingReply reply = await ping.SendPingAsync(target, timeoutMilliseconds)
                .WaitAsync(
                    TimeSpan.FromMilliseconds(timeoutMilliseconds + 500),
                    cancellationToken)
                .ConfigureAwait(false);
            stopwatch.Stop();
            if (reply.Status == IPStatus.Success)
            {
                return Success(
                    testType,
                    target,
                    TimeSpan.FromMilliseconds(reply.RoundtripTime));
            }

            return reply.Status == IPStatus.TimedOut
                ? Timeout(testType, target, stopwatch.Elapsed)
                : Failure(
                    testType,
                    target,
                    $"ICMP sonucu: {reply.Status}.",
                    stopwatch.Elapsed);
        }
        catch (TimeoutException)
        {
            return Timeout(testType, target, stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is PingException or SocketException or InvalidOperationException)
        {
            return Failure(
                testType,
                target,
                "ICMP testi çalıştırılamadı.",
                stopwatch.Elapsed);
        }
    }

    private static async Task<string?> GetPublicIpAddressAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken);
            timeout.CancelAfter(PublicIpTimeout);
            using HttpResponseMessage response = await HttpClient.GetAsync(
                    PublicIpUri,
                    HttpCompletionOption.ResponseHeadersRead,
                    timeout.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is > 128)
            {
                return null;
            }

            string value = (await response.Content
                    .ReadAsStringAsync(timeout.Token)
                    .ConfigureAwait(false))
                .Trim();
            return value.Length <= 128 && IPAddress.TryParse(value, out IPAddress? address)
                ? address.ToString()
                : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or OperationCanceledException or FormatException)
        {
            Trace.TraceWarning($"Kamu IP adresi alınamadı: {exception.Message}");
            return null;
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "BilgisayarSaglikKontrol/1.0");
        return client;
    }

    private static NetworkCheckResult Success(
        string type,
        string target,
        TimeSpan duration) =>
        new(type, target, NetworkCheckState.Success, duration, null);

    private static NetworkCheckResult Failure(
        string type,
        string? target,
        string errorMessage,
        TimeSpan? duration = null) =>
        new(type, target, NetworkCheckState.Failure, duration, errorMessage);

    private static NetworkCheckResult Timeout(
        string type,
        string target,
        TimeSpan duration) =>
        new(
            type,
            target,
            NetworkCheckState.Timeout,
            duration,
            "Test zaman aşımına uğradı.");

    private static bool IsUsableIPv4(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork &&
        !IPAddress.IsLoopback(address) &&
        !address.Equals(IPAddress.Any) &&
        !address.ToString().StartsWith("169.254.", StringComparison.Ordinal);

    private static bool IsPhysicalInternetType(NetworkInterface networkInterface) =>
        networkInterface.NetworkInterfaceType is
            NetworkInterfaceType.Ethernet or
            NetworkInterfaceType.Ethernet3Megabit or
            NetworkInterfaceType.FastEthernetFx or
            NetworkInterfaceType.FastEthernetT or
            NetworkInterfaceType.GigabitEthernet or
            NetworkInterfaceType.Wireless80211;

    private static bool IsLikelyVirtual(NetworkInterface networkInterface)
    {
        string value = $"{networkInterface.Name} {networkInterface.Description}";
        string[] markers =
        [
            "virtual", "hyper-v", "vmware", "virtualbox", "vbox",
            "loopback", "pseudo", "bluetooth", "teredo"
        ];
        return markers.Any(marker =>
            value.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static string GetConnectionType(NetworkInterface networkInterface) =>
        networkInterface.NetworkInterfaceType switch
        {
            NetworkInterfaceType.Wireless80211 => "Wi-Fi",
            NetworkInterfaceType.Ethernet or
            NetworkInterfaceType.Ethernet3Megabit or
            NetworkInterfaceType.FastEthernetFx or
            NetworkInterfaceType.FastEthernetT or
            NetworkInterfaceType.GigabitEthernet => "Ethernet",
            NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp => "VPN / Tünel",
            _ => "Diğer"
        };

    private static string? FormatMacAddress(NetworkInterface networkInterface)
    {
        byte[] bytes = networkInterface.GetPhysicalAddress().GetAddressBytes();
        return bytes.Length == 0
            ? null
            : string.Join("-", bytes.Select(value => value.ToString("X2")));
    }

    private static string NormalizeMacAddress(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : new string(value.Where(char.IsLetterOrDigit).ToArray());

    private static double? GetLinkSpeedMbps(NetworkInterface? networkInterface) =>
        networkInterface is not null && networkInterface.Speed > 0
            ? networkInterface.Speed / 1_000_000D
            : null;

    private sealed record AdapterCandidate(
        NetworkInterface NetworkInterface,
        IPAddress IPv4Address,
        IPAddress? SubnetMask,
        IPAddress? GatewayAddress,
        IReadOnlyList<IPAddress> DnsServers,
        bool HasIPv6,
        bool IsLikelyVirtual);

    private sealed record AdapterConfiguration(
        bool? DhcpEnabled,
        IReadOnlyList<string> DnsServers);
}
