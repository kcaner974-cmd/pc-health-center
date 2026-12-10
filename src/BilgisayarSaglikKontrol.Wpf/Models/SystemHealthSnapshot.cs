using BilgisayarSaglikKontrol.Wpf.Diagnostics;

namespace BilgisayarSaglikKontrol.Wpf.Models;

public enum SystemHealthStatusLevel
{
    Good,
    Attention,
    High,
    Critical
}

public enum HealthSecurityStatusLevel
{
    Unknown,
    Good,
    Warning,
    Unavailable
}

public sealed record HealthScoreContribution(
    string DiagnosticId,
    string Title,
    DiagnosticSeverity Severity,
    DiagnosticCategory Category,
    int Penalty,
    string Reason);

public sealed record SystemHealthScore(
    int Value,
    int BaseScore,
    int TotalPenalty,
    IReadOnlyList<HealthScoreContribution> Contributions);

public sealed record SystemStatusResult(
    SystemHealthStatusLevel Level,
    string StatusText,
    string Explanation);

public sealed record PerformanceStatusResult(
    SystemHealthStatusLevel Level,
    string StatusText,
    int ActiveFindingCount,
    string Explanation);

public sealed record SecurityStatusResult(
    HealthSecurityStatusLevel Level,
    string StatusText);

public sealed record SystemHealthSnapshot(
    SystemHealthScore HealthScore,
    SystemStatusResult SystemStatusResult,
    PerformanceStatusResult PerformanceStatusResult,
    SecurityStatusResult SecurityStatusResult,
    int ActiveFindingCount,
    int CriticalCount,
    int HighCount,
    int WarningCount,
    int InfoCount,
    DateTimeOffset CalculatedAt,
    string Explanation,
    IReadOnlyList<DiagnosticResult> ActiveFindings)
{
    public int Score => HealthScore.Value;

    public string Status => SystemStatusResult.StatusText;

    public string PerformanceStatus => PerformanceStatusResult.StatusText;

    public string SecurityStatus => SecurityStatusResult.StatusText;

    public IReadOnlyList<HealthScoreContribution> Contributions =>
        HealthScore.Contributions;
}
