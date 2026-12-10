using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public sealed class WindowsEndpointMetricProvider(IHttpClientFactory httpClientFactory)
    : IEndpointMetricProvider
{
    private const string InternetProbeHost = "www.msftconnecttest.com";
    private const string InternetProbeUrl = "http://www.msftconnecttest.com/connecttest.txt";
    private const string InternetProbeExpectedContent = "Microsoft Connect Test";

    public Task<ProcessorMetrics?> ReadProcessorAsync(CancellationToken cancellationToken = default) =>
        Task.Run<ProcessorMetrics?>(() => ReadProcessor(cancellationToken), cancellationToken);

    public Task<MemoryMetrics?> ReadMemoryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PhysicalMemoryMetrics metrics = PhysicalMemoryMetricsReader.Read();
        return Task.FromResult<MemoryMetrics?>(new MemoryMetrics(
            metrics.TotalBytes,
            metrics.UsedBytes,
            metrics.AvailableBytes,
            metrics.UsagePercent));
    }

    public Task<DiskMetrics?> ReadSystemDiskAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? root = Path.GetPathRoot(Environment.SystemDirectory);
        if (string.IsNullOrWhiteSpace(root))
        {
            return Task.FromResult<DiskMetrics?>(null);
        }

        var drive = new DriveInfo(root);
        if (!drive.IsReady || drive.TotalSize <= 0)
        {
            return Task.FromResult<DiskMetrics?>(null);
        }

        long used = drive.TotalSize - drive.AvailableFreeSpace;
        double usage = Math.Clamp(used / (double)drive.TotalSize * 100D, 0D, 100D);
        return Task.FromResult<DiskMetrics?>(new DiskMetrics(
            drive.TotalSize,
            used,
            drive.AvailableFreeSpace,
            usage));
    }

    public Task<IReadOnlyList<EndpointDriveSnapshot>?> ReadDrivesAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<EndpointDriveSnapshot>();
        string? systemRoot = Path.GetPathRoot(Environment.SystemDirectory);
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                long total = drive.TotalSize;
                if (total <= 0) continue;
                long free = drive.TotalFreeSpace;
                long used = total - free;
                result.Add(new EndpointDriveSnapshot(drive.Name, drive.VolumeLabel, drive.DriveFormat,
                    string.Equals(drive.Name, systemRoot, StringComparison.OrdinalIgnoreCase),
                    total, used, free, Math.Clamp(used * 100D / total, 0D, 100D)));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // A locked or disappearing volume must not discard the remaining drives.
            }
        }
        return Task.FromResult<IReadOnlyList<EndpointDriveSnapshot>?>(result);
    }

    public Task<RuntimeMetrics?> ReadRuntimeAsync(CancellationToken cancellationToken = default) =>
        Task.Run<RuntimeMetrics?>(() => ReadRuntime(cancellationToken), cancellationToken);

    public async Task<NetworkConnectivityMetrics?> ReadNetworkConnectivityAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        NetworkInterface[] activeAdapters = NetworkInterface.GetAllNetworkInterfaces()
            .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                              adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .ToArray();

        string[] dnsServers = activeAdapters
            .SelectMany(adapter => adapter.GetIPProperties().DnsAddresses)
            .Where(address => address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6)
            .Select(address => address.ToString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        IPAddress? gatewayAddress = activeAdapters
            .SelectMany(adapter => adapter.GetIPProperties().GatewayAddresses)
            .Select(gateway => gateway.Address)
            .FirstOrDefault(address =>
                address.AddressFamily == AddressFamily.InterNetwork &&
                !address.Equals(IPAddress.Any));

        bool? dnsAvailable = await TryResolveDnsAsync(cancellationToken).ConfigureAwait(false);
        (bool? available, double? milliseconds) gateway = await TryPingGatewayAsync(
            gatewayAddress,
            cancellationToken).ConfigureAwait(false);
        bool? internetAvailable = await TryHttpProbeAsync(cancellationToken).ConfigureAwait(false);

        return new NetworkConnectivityMetrics(
            internetAvailable,
            dnsServers,
            gatewayAddress?.ToString(),
            dnsAvailable,
            gateway.available,
            gateway.milliseconds,
            InternetProbeUrl);
    }

    private static ProcessorMetrics ReadProcessor(CancellationToken cancellationToken)
    {
        string? model = null;
        uint physicalCores = 0;
        uint logicalProcessors = 0;

        using (var searcher = new ManagementObjectSearcher(
                   "SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
        using (ManagementObjectCollection results = searcher.Get())
        {
            foreach (ManagementObject item in results)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (item)
                {
                    model ??= item["Name"]?.ToString()?.Trim();
                    physicalCores += ConvertToUInt32(item["NumberOfCores"]);
                    logicalProcessors += ConvertToUInt32(item["NumberOfLogicalProcessors"]);
                }
            }
        }

        return new ProcessorMetrics(
            model,
            physicalCores == 0 ? null : physicalCores,
            logicalProcessors == 0 ? null : logicalProcessors,
            ReadCpuUsagePercent(cancellationToken));
    }

    private static double? ReadCpuUsagePercent(CancellationToken cancellationToken)
    {
        using var searcher = new ManagementObjectSearcher(
            "SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'");
        using ManagementObjectCollection results = searcher.Get();
        foreach (ManagementObject item in results)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (item)
            {
                if (double.TryParse(
                    item["PercentProcessorTime"]?.ToString(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double usage))
                {
                    return Math.Clamp(usage, 0D, 100D);
                }
            }
        }

        return null;
    }

    private static RuntimeMetrics ReadRuntime(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset? lastBoot = null;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT LastBootUpTime FROM Win32_OperatingSystem");
            using ManagementObjectCollection results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (item)
                {
                    string? value = item["LastBootUpTime"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        DateTime bootLocal = ManagementDateTimeConverter.ToDateTime(value);
                        lastBoot = new DateTimeOffset(bootLocal).ToUniversalTime();
                    }

                    break;
                }
            }
        }
        catch (ManagementException)
        {
            // TickCount64 remains a non-elevated fallback when WMI is unavailable.
        }
        catch (UnauthorizedAccessException)
        {
            // The Agent must continue without administrator privileges.
        }

        TimeSpan uptime = lastBoot.HasValue
            ? now - lastBoot.Value
            : TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (uptime < TimeSpan.Zero)
        {
            uptime = TimeSpan.Zero;
        }

        lastBoot ??= now - uptime;
        return new RuntimeMetrics(uptime, lastBoot);
    }

    private static async Task<bool?> TryResolveDnsAsync(CancellationToken cancellationToken)
    {
        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(
                InternetProbeHost,
                cancellationToken).ConfigureAwait(false);
            return addresses.Length > 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static async Task<(bool? Available, double? Milliseconds)> TryPingGatewayAsync(
        IPAddress? gatewayAddress,
        CancellationToken cancellationToken)
    {
        if (gatewayAddress is null)
        {
            return (null, null);
        }

        try
        {
            using var ping = new Ping();
            Stopwatch stopwatch = Stopwatch.StartNew();
            PingReply reply = await ping.SendPingAsync(gatewayAddress, 2000).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            stopwatch.Stop();
            return reply.Status == IPStatus.Success
                ? (true, Math.Max(0D, stopwatch.Elapsed.TotalMilliseconds))
                : (false, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (PingException)
        {
            return (false, null);
        }
    }

    private async Task<bool?> TryHttpProbeAsync(CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await httpClientFactory
                .CreateClient("InternetProbe")
                .GetAsync(InternetProbeUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength is > 1024)
            {
                return false;
            }

            string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return string.Equals(
                content.Trim(),
                InternetProbeExpectedContent,
                StringComparison.Ordinal);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    private static uint ConvertToUInt32(object? value)
    {
        try
        {
            return value is null ? 0U : Convert.ToUInt32(value, CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException)
        {
            return 0U;
        }
    }
}
