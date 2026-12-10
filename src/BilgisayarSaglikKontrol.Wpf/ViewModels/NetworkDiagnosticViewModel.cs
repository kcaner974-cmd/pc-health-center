using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class NetworkDiagnosticViewModel
{
    public string? Severity { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? RecommendedAction { get; init; }
    public Brush? StatusBrush { get; init; }
}
