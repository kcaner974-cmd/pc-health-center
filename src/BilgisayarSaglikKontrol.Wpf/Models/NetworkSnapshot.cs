namespace BilgisayarSaglikKontrol.Wpf.Models;

public enum NetworkCheckState
{
    NotTested,
    Success,
    Failure,
    Timeout
}

public sealed record NetworkCheckResult(
    string TestType,
    string? Target,
    NetworkCheckState State,
    TimeSpan? Duration,
    string? ErrorMessage);

public sealed record NetworkSnapshot(
    bool HasActiveAdapter,
    string? ConnectionType,
    string? AdapterName,
    string? AdapterDescription,
    string? LocalIPv4,
    string? SubnetMask,
    string? DefaultGateway,
    IReadOnlyList<string> DnsServers,
    string? MacAddress,
    double? LinkSpeedMbps,
    bool? IsDhcpEnabled,
    bool HasIPv6,
    string? PublicIpAddress,
    NetworkCheckResult GatewayCheck,
    NetworkCheckResult DnsCheck,
    NetworkCheckResult InternetCheck,
    NetworkCheckResult PingCheck,
    DateTimeOffset Timestamp)
{
    public bool InternetAvailable =>
        InternetCheck.State == NetworkCheckState.Success;

    public bool GatewayReachable =>
        GatewayCheck.State == NetworkCheckState.Success;

    public bool DnsResolutionSuccessful =>
        DnsCheck.State == NetworkCheckState.Success;

    public double? PingMilliseconds =>
        PingCheck.State == NetworkCheckState.Success
            ? PingCheck.Duration?.TotalMilliseconds
            : null;
}
