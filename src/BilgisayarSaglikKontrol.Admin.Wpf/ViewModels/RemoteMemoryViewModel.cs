using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Contracts;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteMemoryViewModel : ViewModelBase, IRemoteEndpointViewModel
{
    private EndpointRowViewModel _endpoint;
    public RemoteMemoryViewModel(EndpointRowViewModel endpoint) => _endpoint = endpoint;
    private EndpointTelemetrySnapshot Telemetry => _endpoint.Status.Telemetry;
    public string? LoadingMessage => null;
    public double? UsagePercentage => Telemetry.MemoryUsagePercent;
    public string UsageStatus => _endpoint.MemoryStatusText;
    public Brush UsageAccentBrush => ResolveMetricBrush(Telemetry.MemoryUsagePercent);
    public string? TotalMemory => FormatBytes(Telemetry.MemoryTotalBytes);
    public string? UsedMemory => FormatBytes(Telemetry.MemoryUsedBytes);
    public string? AvailableMemory => FormatBytes(Telemetry.MemoryAvailableBytes);
    public string? TotalSlotCountSummary => null;
    public string? UsedSlotCountSummary => null;
    public string? MemoryTypeSummary => null;
    public string? TotalCapacitySummary => TotalMemory;
    public ObservableCollection<MemorySlotViewModel> MemorySlots { get; } = [];
    public ObservableCollection<ProcessMemoryViewModel> TopProcesses { get; } = [];
    public void UpdateEndpoint(EndpointRowViewModel endpoint) { _endpoint = endpoint; foreach (string name in new[] { nameof(UsagePercentage), nameof(UsageStatus), nameof(UsageAccentBrush), nameof(TotalMemory), nameof(UsedMemory), nameof(AvailableMemory), nameof(TotalCapacitySummary) }) RaisePropertyChanged(name); }
    private static string? FormatBytes(ulong? value) => value.HasValue ? $"{value.Value / 1_073_741_824D:N1} GB" : null;
    private static Brush ResolveMetricBrush(double? value) => Application.Current?.TryFindResource(value switch { >= 90 => "CriticalBrush", >= 75 => "WarningBrush", null => "NeutralStatusBrush", _ => "SuccessBrush" }) as Brush ?? Brushes.SlateGray;
}
