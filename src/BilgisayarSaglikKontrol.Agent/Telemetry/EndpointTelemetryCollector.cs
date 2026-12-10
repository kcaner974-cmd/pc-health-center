using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public sealed class EndpointTelemetryCollector(
    IComputerIdentityProvider identityProvider,
    IEndpointMetricProvider metricProvider,
    ILogger<EndpointTelemetryCollector> logger) : IEndpointTelemetryCollector
{
    public async Task<EndpointTelemetrySnapshot> CollectAsync(
        CancellationToken cancellationToken = default)
    {
        ComputerIdentity identity = await ReadIdentitySafelyAsync(cancellationToken)
            .ConfigureAwait(false);

        ProcessorMetrics? processor = await ReadSafelyAsync(
            "processor",
            metricProvider.ReadProcessorAsync,
            cancellationToken).ConfigureAwait(false);
        MemoryMetrics? memory = await ReadSafelyAsync(
            "memory",
            metricProvider.ReadMemoryAsync,
            cancellationToken).ConfigureAwait(false);
        DiskMetrics? disk = await ReadSafelyAsync(
            "system disk",
            metricProvider.ReadSystemDiskAsync,
            cancellationToken).ConfigureAwait(false);
        var drives = await ReadSafelyAsync("local drives", metricProvider.ReadDrivesAsync,
            cancellationToken).ConfigureAwait(false);
        RuntimeMetrics? runtime = await ReadSafelyAsync(
            "system runtime",
            metricProvider.ReadRuntimeAsync,
            cancellationToken).ConfigureAwait(false);
        NetworkConnectivityMetrics? network = await ReadSafelyAsync(
            "network connectivity",
            metricProvider.ReadNetworkConnectivityAsync,
            cancellationToken).ConfigureAwait(false);

        return new EndpointTelemetrySnapshot(
            identity.ComputerName,
            identity.LoggedOnUser,
            identity.DomainName,
            identity.LocalIpAddress,
            identity.OperatingSystem,
            identity.Manufacturer,
            identity.Model,
            DateTimeOffset.UtcNow,
            HealthScore: null,
            HealthStatus: null,
            CpuUsagePercent: processor?.UsagePercent,
            MemoryUsagePercent: memory?.UsagePercent,
            SystemDiskUsagePercent: disk?.UsagePercent,
            InternetAvailable: network?.InternetAvailable,
            ActiveIssueCount: null,
            CriticalIssueCount: null,
            WarningIssueCount: null,
            ProcessorModel: processor?.Model,
            PhysicalCoreCount: processor?.PhysicalCoreCount,
            LogicalProcessorCount: processor?.LogicalProcessorCount,
            MemoryTotalBytes: memory?.TotalBytes,
            MemoryUsedBytes: memory?.UsedBytes,
            MemoryAvailableBytes: memory?.AvailableBytes,
            SystemDiskTotalBytes: disk?.TotalBytes,
            SystemDiskUsedBytes: disk?.UsedBytes,
            SystemDiskFreeBytes: disk?.FreeBytes,
            Uptime: runtime?.Uptime,
            LastBootTimeUtc: runtime?.LastBootTimeUtc,
            DnsServers: network?.DnsServers,
            DefaultGateway: network?.DefaultGateway,
            DnsAvailable: network?.DnsAvailable,
            GatewayAvailable: network?.GatewayAvailable,
            GatewayPingMilliseconds: network?.GatewayPingMilliseconds,
            InternetCheckTarget: network?.InternetCheckTarget,
            Drives: drives);
    }

    private async Task<ComputerIdentity> ReadIdentitySafelyAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await identityProvider.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Computer identity could not be read; partial telemetry will continue.");
            return new ComputerIdentity(Environment.MachineName, null, null, null, null, null, null);
        }
    }

    private async Task<T?> ReadSafelyAsync<T>(
        string metricName,
        Func<CancellationToken, Task<T?>> read,
        CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await read(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Metric {MetricName} could not be read; collection will continue.", metricName);
            return null;
        }
    }
}
