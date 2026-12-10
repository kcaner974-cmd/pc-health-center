using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class SystemHealthService : ISystemHealthService
{
    private readonly object _sync = new();
    private SystemHealthSnapshot? _current;

    public SystemHealthSnapshot? Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    public SystemHealthSnapshot Update(
        IEnumerable<DiagnosticResult> activeFindings,
        SecurityEvaluation? securityEvaluation,
        DateTimeOffset calculatedAt)
    {
        ArgumentNullException.ThrowIfNull(activeFindings);

        DiagnosticResult[] uniqueActiveFindings = activeFindings
            .Where(finding => finding.IsActive)
            .GroupBy(finding => finding.Id, StringComparer.Ordinal)
            .Select(group => group
                .OrderByDescending(finding => finding.Severity)
                .ThenBy(finding => finding.DetectedAt)
                .First())
            .OrderByDescending(finding => finding.Severity)
            .ThenBy(finding => finding.Category)
            .ThenBy(finding => finding.Id, StringComparer.Ordinal)
            .ToArray();

        SystemHealthSnapshot snapshot = CreateSnapshot(
            uniqueActiveFindings,
            securityEvaluation,
            calculatedAt);
        lock (_sync)
        {
            _current = snapshot;
            return snapshot;
        }
    }

    private static SystemHealthSnapshot CreateSnapshot(
        IReadOnlyList<DiagnosticResult> findings,
        SecurityEvaluation? securityEvaluation,
        DateTimeOffset calculatedAt)
    {
        var contributions = new List<HealthScoreContribution>(findings.Count);
        int totalPenalty = 0;
        int appliedInfoPenalty = 0;
        foreach (DiagnosticResult finding in findings)
        {
            int penalty = HealthScorePolicy.GetPenalty(finding.Severity);
            if (finding.Severity == DiagnosticSeverity.Info)
            {
                int remainingInfoPenalty = Math.Max(
                    0,
                    HealthScorePolicy.MaximumTotalInfoPenalty - appliedInfoPenalty);
                penalty = Math.Min(penalty, remainingInfoPenalty);
                appliedInfoPenalty += penalty;
            }

            if (penalty <= 0)
            {
                continue;
            }

            totalPenalty += penalty;
            contributions.Add(new HealthScoreContribution(
                finding.Id,
                finding.Title,
                finding.Severity,
                finding.Category,
                penalty,
                $"{finding.Title}: {SeverityText(finding.Severity)} bulgu"));
        }

        int score = Math.Clamp(
            HealthScorePolicy.BaseScore - totalPenalty,
            0,
            HealthScorePolicy.BaseScore);
        SystemStatusResult systemStatus = CreateSystemStatus(score, findings);
        PerformanceStatusResult performanceStatus = CreatePerformanceStatus(findings);
        SecurityStatusResult securityStatus = CreateSecurityStatus(securityEvaluation);
        string explanation = CreateExplanation(score, contributions, findings.Count);

        return new SystemHealthSnapshot(
            new SystemHealthScore(
                score,
                HealthScorePolicy.BaseScore,
                totalPenalty,
                contributions.ToArray()),
            systemStatus,
            performanceStatus,
            securityStatus,
            findings.Count,
            findings.Count(finding => finding.Severity == DiagnosticSeverity.Critical),
            findings.Count(finding => finding.Severity == DiagnosticSeverity.High),
            findings.Count(finding => finding.Severity == DiagnosticSeverity.Warning),
            findings.Count(finding => finding.Severity == DiagnosticSeverity.Info),
            calculatedAt,
            explanation,
            findings.ToArray());
    }

    private static SystemStatusResult CreateSystemStatus(
        int score,
        IReadOnlyList<DiagnosticResult> findings)
    {
        SystemHealthStatusLevel scoreLevel = HealthScorePolicy.GetScoreLevel(score);
        SystemHealthStatusLevel severityLevel = findings.Count == 0
            ? SystemHealthStatusLevel.Good
            : findings.Max(finding =>
                HealthScorePolicy.GetSeverityLevel(finding.Severity));
        SystemHealthStatusLevel level = (SystemHealthStatusLevel)Math.Max(
            (int)scoreLevel,
            (int)severityLevel);
        string explanation = findings.Count == 0
            ? "Bilinen aktif teşhis kurallarında ciddi sorun tespit edilmedi."
            : $"{findings.Count} aktif teşhis bulgusu değerlendirildi; en yüksek seviye " +
              $"{HealthScorePolicy.GetStatusText(severityLevel)}.";
        return new SystemStatusResult(
            level,
            HealthScorePolicy.GetStatusText(level),
            explanation);
    }

    private static PerformanceStatusResult CreatePerformanceStatus(
        IReadOnlyList<DiagnosticResult> findings)
    {
        DiagnosticResult[] performanceFindings = findings
            .Where(finding => HealthScorePolicy.AffectsPerformance(finding.Category))
            .ToArray();
        SystemHealthStatusLevel level = performanceFindings.Length == 0
            ? SystemHealthStatusLevel.Good
            : performanceFindings.Max(finding =>
                HealthScorePolicy.GetSeverityLevel(finding.Severity));
        string explanation = performanceFindings.Length == 0
            ? "Aktif performans, bellek, depolama veya sıcaklık bulgusu yok."
            : $"{performanceFindings.Length} aktif performansla ilişkili bulgu değerlendirildi.";
        return new PerformanceStatusResult(
            level,
            HealthScorePolicy.GetStatusText(level),
            performanceFindings.Length,
            explanation);
    }

    private static SecurityStatusResult CreateSecurityStatus(
        SecurityEvaluation? evaluation) => evaluation?.Level switch
    {
        SecurityEvaluationLevel.Good => new SecurityStatusResult(
            HealthSecurityStatusLevel.Good,
            evaluation.StatusText),
        SecurityEvaluationLevel.Warning => new SecurityStatusResult(
            HealthSecurityStatusLevel.Warning,
            evaluation.StatusText),
        SecurityEvaluationLevel.Unavailable => new SecurityStatusResult(
            HealthSecurityStatusLevel.Unavailable,
            evaluation.StatusText),
        _ => new SecurityStatusResult(HealthSecurityStatusLevel.Unknown, "--")
    };

    private static string CreateExplanation(
        int score,
        IReadOnlyList<HealthScoreContribution> contributions,
        int activeFindingCount)
    {
        string heading = $"Sistem Sağlığı: {score} / {HealthScorePolicy.BaseScore}";
        if (contributions.Count == 0)
        {
            return activeFindingCount == 0
                ? $"{heading}{Environment.NewLine}Aktif puan cezası üreten teşhis bulgusu yok. Bu sonuç bilgisayarın kusursuz olduğu anlamına gelmez."
                : $"{heading}{Environment.NewLine}Aktif bulgular merkezi puan politikasında ek ceza üretmedi.";
        }

        string breakdown = string.Join(
            Environment.NewLine,
            contributions.Select(contribution =>
                $"- {contribution.Title}: -{contribution.Penalty}"));
        return $"{heading}{Environment.NewLine}Puanı etkileyenler:{Environment.NewLine}{breakdown}";
    }

    private static string SeverityText(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "Bilgi",
        DiagnosticSeverity.Warning => "Dikkat",
        DiagnosticSeverity.High => "Yüksek",
        DiagnosticSeverity.Critical => "Kritik",
        _ => severity.ToString()
    };
}
