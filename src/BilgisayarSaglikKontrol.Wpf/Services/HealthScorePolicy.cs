using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public static class HealthScorePolicy
{
    public const int BaseScore = 100;
    public const int InfoPenalty = 2;
    public const int WarningPenalty = 7;
    public const int HighPenalty = 15;
    public const int CriticalPenalty = 30;
    public const int MaximumTotalInfoPenalty = 5;

    private static readonly IReadOnlySet<DiagnosticCategory>
        PerformanceCategories = new HashSet<DiagnosticCategory>
        {
            DiagnosticCategory.Performance,
            DiagnosticCategory.Memory,
            DiagnosticCategory.Storage,
            DiagnosticCategory.Temperature
        };

    public static int GetPenalty(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => InfoPenalty,
        DiagnosticSeverity.Warning => WarningPenalty,
        DiagnosticSeverity.High => HighPenalty,
        DiagnosticSeverity.Critical => CriticalPenalty,
        _ => 0
    };

    public static bool AffectsPerformance(DiagnosticCategory category) =>
        PerformanceCategories.Contains(category);

    public static SystemHealthStatusLevel GetScoreLevel(int score) => score switch
    {
        >= 90 => SystemHealthStatusLevel.Good,
        >= 75 => SystemHealthStatusLevel.Attention,
        >= 50 => SystemHealthStatusLevel.High,
        _ => SystemHealthStatusLevel.Critical
    };

    public static SystemHealthStatusLevel GetSeverityLevel(
        DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Critical => SystemHealthStatusLevel.Critical,
        DiagnosticSeverity.High => SystemHealthStatusLevel.High,
        DiagnosticSeverity.Warning => SystemHealthStatusLevel.Attention,
        _ => SystemHealthStatusLevel.Good
    };

    public static string GetStatusText(SystemHealthStatusLevel level) => level switch
    {
        SystemHealthStatusLevel.Good => "İyi",
        SystemHealthStatusLevel.Attention => "Dikkat",
        SystemHealthStatusLevel.High => "Yüksek",
        SystemHealthStatusLevel.Critical => "Kritik",
        _ => "--"
    };
}
