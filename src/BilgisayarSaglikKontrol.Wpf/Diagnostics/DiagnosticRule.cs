using System.Globalization;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public enum DiagnosticRuleAction
{
    NoChange,
    Report,
    Resolve
}

public readonly record struct DiagnosticRuleEvaluation(
    DiagnosticRuleAction Action,
    DiagnosticResult? Finding)
{
    public static DiagnosticRuleEvaluation NoChange() =>
        new(DiagnosticRuleAction.NoChange, null);

    public static DiagnosticRuleEvaluation Report(DiagnosticResult finding) =>
        new(DiagnosticRuleAction.Report, finding);

    public static DiagnosticRuleEvaluation Resolve() =>
        new(DiagnosticRuleAction.Resolve, null);
}

public abstract class DiagnosticRule(string id) : IDiagnosticRule
{
    public string Id { get; } = id;

    public abstract DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding);

    protected DiagnosticResult CreateFinding(
        DiagnosticContext context,
        string title,
        string description,
        DiagnosticCategory category,
        DiagnosticSeverity severity,
        string metricName,
        string? currentValue,
        string thresholdDescription,
        TimeSpan? duration,
        string recommendation,
        string source,
        string? technicalDetails = null,
        DiagnosticActionTarget actionTarget = DiagnosticActionTarget.None) =>
        new(
            Id,
            title,
            description,
            category,
            severity,
            context.EvaluatedAt,
            metricName,
            currentValue,
            thresholdDescription,
            duration,
            new DiagnosticRecommendation(
                recommendation,
                actionTarget,
                DiagnosticActionText.GetDefaultLabel(actionTarget)),
            true,
            source,
            null,
            technicalDetails);

    protected static string FormatPercent(double? value) =>
        value.HasValue
            ? $"%{value.Value.ToString("0.0", CultureInfo.CurrentCulture)}"
            : "--";

    protected static string FormatCelsius(double? value) =>
        value.HasValue
            ? $"{value.Value.ToString("0.0", CultureInfo.CurrentCulture)} °C"
            : "--";
}
