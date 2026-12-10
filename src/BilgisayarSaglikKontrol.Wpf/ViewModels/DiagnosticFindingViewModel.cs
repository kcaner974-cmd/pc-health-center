using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class DiagnosticFindingViewModel
{
    public DiagnosticFindingViewModel(DiagnosticResult finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        Id = finding.Id;
        Title = LocalizedText.Translate(finding.Title);
        Description = LocalizedText.Translate(finding.Description);
        Severity = LocalizedText.Translate(FormatSeverity(finding.Severity));
        Category = LocalizedText.Translate(FormatCategory(finding.Category));
        DetectedAt = finding.DetectedAt.ToLocalTime().ToString("G", CultureInfo.CurrentCulture);
        CurrentValue = finding.CurrentValue is null
            ? null
            : LocalizedText.Translate(finding.CurrentValue);
        Recommendation = LocalizedText.Translate(finding.Recommendation.Text);
        ActionTarget = finding.Recommendation.ActionTarget;
        HasAction = finding.Recommendation.HasAction;
        ActionLabel = string.IsNullOrWhiteSpace(finding.Recommendation.ActionLabel)
            ? null
            : LocalizedText.Translate(finding.Recommendation.ActionLabel);
        TechnicalDetails = finding.TechnicalDetails is null
            ? null
            : LocalizedText.Translate(finding.TechnicalDetails);
        AccentBrush = ResolveSeverityBrush(finding.Severity);
    }

    public string Id { get; }
    public string Title { get; }
    public string Description { get; }
    public string Severity { get; }
    public string Category { get; }
    public string DetectedAt { get; }
    public string? CurrentValue { get; }
    public string Recommendation { get; }
    public DiagnosticActionTarget ActionTarget { get; }
    public bool HasAction { get; }
    public string? ActionLabel { get; }
    public string? TechnicalDetails { get; }
    public Brush AccentBrush { get; }

    private static string FormatSeverity(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "Bilgi",
        DiagnosticSeverity.Warning => "Dikkat",
        DiagnosticSeverity.High => "Yüksek",
        DiagnosticSeverity.Critical => "Kritik",
        _ => severity.ToString()
    };

    private static string FormatCategory(DiagnosticCategory category) => category switch
    {
        DiagnosticCategory.Performance => "Performans",
        DiagnosticCategory.Memory => "Bellek",
        DiagnosticCategory.Storage => "Depolama",
        DiagnosticCategory.Temperature => "Sıcaklık",
        DiagnosticCategory.Network => "Ağ",
        DiagnosticCategory.Update => "Güncelleme",
        DiagnosticCategory.Security => "Güvenlik",
        DiagnosticCategory.System => "Sistem",
        _ => category.ToString()
    };

    private static Brush ResolveSeverityBrush(DiagnosticSeverity severity)
    {
        string key = severity switch
        {
            DiagnosticSeverity.Info => "AccentBrush",
            DiagnosticSeverity.Warning => "WarningBrush",
            DiagnosticSeverity.High => "HighBrush",
            DiagnosticSeverity.Critical => "CriticalBrush",
            _ => "MutedTextBrush"
        };
        return Application.Current?.TryFindResource(key) as Brush ?? Brushes.SlateGray;
    }
}
