namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public sealed record DiagnosticResult(
    string Id,
    string Title,
    string Description,
    DiagnosticCategory Category,
    DiagnosticSeverity Severity,
    DateTimeOffset DetectedAt,
    string MetricName,
    string? CurrentValue,
    string ThresholdDescription,
    TimeSpan? Duration,
    DiagnosticRecommendation Recommendation,
    bool IsActive,
    string? Source = null,
    string? RelatedProcess = null,
    string? TechnicalDetails = null);
