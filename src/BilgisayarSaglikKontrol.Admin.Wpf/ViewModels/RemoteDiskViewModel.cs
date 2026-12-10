using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Contracts;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteDiskViewModel : ViewModelBase, IRemoteEndpointViewModel
{
    private EndpointRowViewModel _endpoint;
    public RemoteDiskViewModel(EndpointRowViewModel endpoint, Action? returnToDashboard = null)
    {
        _endpoint = endpoint;
        SelectDiskCommand = new RelayCommand(value => { if (value is DiskCardViewModel disk) Select(disk); });
        AnalyzeDiskCommand = new RelayCommand(_ => { }, _ => false);
        ReturnToDashboardCommand = new RelayCommand(_ => returnToDashboard?.Invoke(), _ => returnToDashboard is not null);
        ApplyDisk();
    }
    public ObservableCollection<DiskCardViewModel> Disks { get; } = [];
    public ObservableCollection<DetailItemViewModel> SelectedDiskProperties { get; } = [];
    public ObservableCollection<DiskUsageCategoryViewModel> UsageCategories { get; } = [];
    public ICommand SelectDiskCommand { get; }
    public ICommand AnalyzeDiskCommand { get; }
    public ICommand ReturnToDashboardCommand { get; }
    public string? LoadingMessage => null;
    public string EmptyMessage => Disks.Count == 0 ? "Sistem diski telemetrisi bekleniyor." : string.Empty;
    public bool IsUsageAnalysisLoading => false;
    public string UsageAnalysisStatus => "Uzak klasör analizi güvenlik nedeniyle çalıştırılmaz.";
    public void UpdateEndpoint(EndpointRowViewModel endpoint) { _endpoint = endpoint; ApplyDisk(); RaisePropertyChanged(nameof(EmptyMessage)); }
    private void ApplyDisk()
    {
        string? selectedName = Disks.FirstOrDefault(d => d.IsSelected)?.Name;
        Disks.Clear(); SelectedDiskProperties.Clear();
        EndpointTelemetrySnapshot t = _endpoint.Status.Telemetry;
        if (t.Drives is not null)
        {
            foreach (var drive in t.Drives)
            {
                var disk = new DiskInfo(drive.Name, drive.VolumeLabel ?? "", drive.FileSystem ?? "",
                    drive.TotalBytes, drive.UsedBytes, drive.FreeBytes, drive.UsagePercent,
                    drive.IsSystemDrive, "Yerel Disk", "Bilinmiyor");
                var state = DashboardMetricStatusPolicy.EvaluateDisk(drive.UsagePercent);
                Disks.Add(new DiskCardViewModel
                {
                    Disk = disk, Name = drive.Name.TrimEnd('\\'), VolumeLabel = drive.VolumeLabel,
                    FileSystem = drive.FileSystem, DiskType = drive.IsSystemDrive ? "Sistem diski" : "Yerel Disk",
                    UsagePercentage = drive.UsagePercent, UsedSpace = FormatBytes(drive.UsedBytes),
                    FreeSpace = FormatBytes(drive.FreeBytes), TotalSpace = FormatBytes(drive.TotalBytes),
                    StatusText = state.StatusText, AccentBrush = ResolveMetricBrush(drive.UsagePercent)
                });
            }
            var selected = Disks.FirstOrDefault(d => d.Name == selectedName)
                ?? Disks.FirstOrDefault(d => d.Disk.IsSystemDrive) ?? Disks.FirstOrDefault();
            if (selected is not null) Select(selected);
            return;
        }
        if (t.SystemDiskTotalBytes is not long total || t.SystemDiskUsedBytes is not long used || t.SystemDiskFreeBytes is not long free) return;
        var info = new DiskInfo("C:\\", "Sistem", "", total, used, free, t.SystemDiskUsagePercent ?? 0, true, "Yerel Disk", "Bilinmiyor");
        var card = new DiskCardViewModel { Disk = info, Name = "C:", VolumeLabel = "Sistem", FileSystem = null, DiskType = "Sistem diski", UsagePercentage = t.SystemDiskUsagePercent, UsedSpace = FormatBytes(used), FreeSpace = FormatBytes(free), TotalSpace = FormatBytes(total), StatusText = _endpoint.DiskStatusText, AccentBrush = ResolveMetricBrush(t.SystemDiskUsagePercent), IsSelected = true };
        Disks.Add(card); Select(card);
    }
    private void Select(DiskCardViewModel card)
    {
        foreach (var disk in Disks) disk.IsSelected = ReferenceEquals(disk, card);
        var d = card.Disk; SelectedDiskProperties.Clear();
        foreach (var item in new[] { new DetailItemViewModel { Label = "Sürücü", Value = card.Name }, new DetailItemViewModel { Label = "Toplam Kapasite", Value = FormatBytes(d.TotalBytes) }, new DetailItemViewModel { Label = "Kullanılan Alan", Value = FormatBytes(d.UsedBytes) }, new DetailItemViewModel { Label = "Boş Alan", Value = FormatBytes(d.FreeBytes) }, new DetailItemViewModel { Label = "Kullanım", Value = $"%{d.UsagePercent:0.#}" }, new DetailItemViewModel { Label = "Veri Kaynağı", Value = "Agent canlı telemetrisi" } }) SelectedDiskProperties.Add(item);
    }
    private static string FormatBytes(long value) => $"{value / 1_073_741_824D:N1} GB";
    private static Brush ResolveMetricBrush(double? value) => Application.Current?.TryFindResource(value switch { >= 90 => "CriticalBrush", >= 75 => "WarningBrush", null => "NeutralStatusBrush", _ => "SuccessBrush" }) as Brush ?? Brushes.SlateGray;
}
