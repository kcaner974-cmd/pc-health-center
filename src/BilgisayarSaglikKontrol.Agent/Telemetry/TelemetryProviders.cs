namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public sealed record ComputerIdentity(
    string ComputerName,
    string? LoggedOnUser,
    string? DomainName,
    string? LocalIpAddress,
    string? OperatingSystem,
    string? Manufacturer,
    string? Model);

public interface IComputerIdentityProvider
{
    Task<ComputerIdentity> ReadAsync(CancellationToken cancellationToken = default);
}

public sealed record ProcessorMetrics(
    string? Model,
    uint? PhysicalCoreCount,
    uint? LogicalProcessorCount,
    double? UsagePercent);

public sealed record MemoryMetrics(
    ulong? TotalBytes,
    ulong? UsedBytes,
    ulong? AvailableBytes,
    double? UsagePercent);

public sealed record DiskMetrics(
    long? TotalBytes,
    long? UsedBytes,
    long? FreeBytes,
    double? UsagePercent);

public sealed record RuntimeMetrics(
    TimeSpan? Uptime,
    DateTimeOffset? LastBootTimeUtc);

public sealed record NetworkConnectivityMetrics(
    bool? InternetAvailable,
    IReadOnlyList<string>? DnsServers,
    string? DefaultGateway,
    bool? DnsAvailable,
    bool? GatewayAvailable,
    double? GatewayPingMilliseconds,
    string? InternetCheckTarget);

public interface IEndpointMetricProvider
{
    Task<IReadOnlyList<BilgisayarSaglikKontrol.Contracts.EndpointDriveSnapshot>?> ReadDrivesAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BilgisayarSaglikKontrol.Contracts.EndpointDriveSnapshot>?>(null);

    Task<ProcessorMetrics?> ReadProcessorAsync(CancellationToken cancellationToken = default);

    Task<MemoryMetrics?> ReadMemoryAsync(CancellationToken cancellationToken = default);

    Task<DiskMetrics?> ReadSystemDiskAsync(CancellationToken cancellationToken = default);

    Task<RuntimeMetrics?> ReadRuntimeAsync(CancellationToken cancellationToken = default);

    Task<NetworkConnectivityMetrics?> ReadNetworkConnectivityAsync(
        CancellationToken cancellationToken = default);
}
