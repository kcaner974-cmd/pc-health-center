namespace BilgisayarSaglikKontrol.Wpf.Models;

public enum CorporateNetworkState { Pass, Warning, Fail, Unavailable }
public enum NetworkProfileKind { Domain, Private, Public, Unknown }
public enum NetworkDiagnosticSeverity { Critical, Warning, Information }

public sealed record NetworkLatencyResult(string Name, string? Target, CorporateNetworkState State, double? AverageMilliseconds, double PacketLossPercent, string? Detail);
public sealed record CorporatePortResult(string Name, int Port, CorporateNetworkState State, string? Detail);
public sealed record NetworkDiagnosticResult(NetworkDiagnosticSeverity Severity, string Title, string Description, string PossibleCause, string RecommendedAction);

public sealed record CorporateNetworkSnapshot(
    bool IsDomainJoined,
    string? DomainName,
    string? DomainControllerHost,
    string? DomainControllerIp,
    NetworkProfileKind Profile,
    bool? DhcpEnabled,
    string? DhcpServer,
    DateTime? LeaseObtained,
    DateTime? LeaseExpires,
    bool IsApipa,
    IReadOnlyList<NetworkLatencyResult> LatencyTests,
    IReadOnlyList<CorporatePortResult> ServiceChecks,
    IReadOnlyList<NetworkDiagnosticResult> Diagnostics,
    DateTimeOffset Timestamp);
