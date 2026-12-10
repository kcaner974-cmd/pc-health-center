using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Contracts;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteSystemInfoViewModel : ViewModelBase, IRemoteEndpointViewModel
{
    private EndpointRowViewModel _endpoint;

    public RemoteSystemInfoViewModel(EndpointRowViewModel endpoint)
    {
        _endpoint = endpoint;
        ShowSystemStatusDetailsCommand = new RelayCommand(_ => { });
        ShowPerformanceStatusDetailsCommand = new RelayCommand(_ => { });
        ApplyDetails();
    }

    private EndpointTelemetrySnapshot Telemetry => _endpoint.Status.Telemetry;
    public string? LoadingMessage => null;
    public string DeviceName => Telemetry.ComputerName;
    public string DeviceSubtitle => Join(Telemetry.Manufacturer, Telemetry.Model);
    public string? UserName => Telemetry.LoggedOnUser;
    public string? UserSubtitle => Telemetry.DomainName;
    public string? OperatingSystem => Telemetry.OperatingSystem;
    public string? OsVersion => null;
    public string? Uptime => FormatUptime(Telemetry.Uptime);
    public string? LastBoot => Telemetry.LastBootTimeUtc?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
    public string SystemStatus => Telemetry.HealthStatus ?? "Veri bekleniyor";
    public string SecurityStatus => "Telemetri bekleniyor";
    public string PerformanceStatus => MetricStatus(Telemetry.CpuUsagePercent, Telemetry.MemoryUsagePercent);
    public string SystemStatusDetail => $"Agent son ölçümü: {Telemetry.TimestampUtc.ToLocalTime():G}";
    public string PerformanceStatusDetail => "CPU, RAM ve disk değerleri Agent üzerinden canlı izleniyor.";
    public ImageSource? WallpaperImage => null;
    public Brush SystemStatusBrush => HealthBrush(Telemetry.HealthScore);
    public Brush SecurityStatusBrush => ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
    public Brush PerformanceStatusBrush => MetricBrush(Telemetry.CpuUsagePercent, Telemetry.MemoryUsagePercent);
    public ICommand ShowSystemStatusDetailsCommand { get; }
    public ICommand ShowPerformanceStatusDetailsCommand { get; }
    public ObservableCollection<DetailItemViewModel> LeftDetails { get; } = [];
    public ObservableCollection<DetailItemViewModel> RightDetails { get; } = [];

    public void UpdateEndpoint(EndpointRowViewModel endpoint)
    {
        _endpoint = endpoint;
        ApplyDetails();
        RaiseAll();
    }

    private void ApplyDetails()
    {
        Replace(LeftDetails,
            new() { Label = "Bilgisayar Adı", Value = Telemetry.ComputerName },
            new() { Label = "Kullanıcı", Value = Telemetry.LoggedOnUser },
            new() { Label = "Etki Alanı / Çalışma Grubu", Value = Telemetry.DomainName },
            new() { Label = "İşletim Sistemi", Value = Telemetry.OperatingSystem },
            new() { Label = "Sistem Üreticisi", Value = Telemetry.Manufacturer },
            new() { Label = "Sistem Modeli", Value = Telemetry.Model },
            new() { Label = "Yerel IPv4", Value = Telemetry.LocalIpAddress },
            new() { Label = "Son Başlatma", Value = LastBoot });
        Replace(RightDetails,
            new() { Label = "İşlemci", Value = Telemetry.ProcessorModel },
            new() { Label = "Çekirdek / İş Parçacığı", Value = $"{Telemetry.PhysicalCoreCount?.ToString() ?? "—"} / {Telemetry.LogicalProcessorCount?.ToString() ?? "—"}" },
            new() { Label = "Toplam RAM", Value = FormatBytes(Telemetry.MemoryTotalBytes) },
            new() { Label = "Kullanılabilir RAM", Value = FormatBytes(Telemetry.MemoryAvailableBytes) },
            new() { Label = "Sistem Diski", Value = "C:" },
            new() { Label = "Toplam Disk", Value = FormatBytes(Telemetry.SystemDiskTotalBytes) },
            new() { Label = "Boş Disk", Value = FormatBytes(Telemetry.SystemDiskFreeBytes) },
            new() { Label = "DNS", Value = Telemetry.DnsServers is { Count: > 0 } dns ? string.Join(", ", dns) : null });
    }

    private void RaiseAll()
    {
        foreach (string name in new[] { nameof(DeviceName), nameof(DeviceSubtitle), nameof(UserName), nameof(UserSubtitle), nameof(OperatingSystem), nameof(OsVersion), nameof(Uptime), nameof(LastBoot), nameof(SystemStatus), nameof(SecurityStatus), nameof(PerformanceStatus), nameof(SystemStatusDetail), nameof(PerformanceStatusDetail), nameof(SystemStatusBrush), nameof(SecurityStatusBrush), nameof(PerformanceStatusBrush) })
            RaisePropertyChanged(name);
    }

    private static void Replace(ObservableCollection<DetailItemViewModel> target, params DetailItemViewModel[] values) { target.Clear(); foreach (var value in values) target.Add(value); }
    private static string Join(params string?[] values) => string.Join(" · ", values.Where(v => !string.IsNullOrWhiteSpace(v)));
    private static string? FormatBytes(ulong? value) => value.HasValue ? $"{value.Value / 1_073_741_824D:N1} GB" : null;
    private static string? FormatBytes(long? value) => value >= 0 ? $"{value.Value / 1_073_741_824D:N1} GB" : null;
    private static string? FormatUptime(TimeSpan? value) => value is TimeSpan uptime ? $"{(int)uptime.TotalDays} gün {uptime.Hours} saat {uptime.Minutes} dakika" : null;
    private static string MetricStatus(params double?[] values) => values.Any(v => v >= 90) ? "Kritik" : values.Any(v => v >= 75) ? "Yüksek" : "Normal";
    private static Brush HealthBrush(int? value) => value switch { >= 80 => ResolveBrush("SuccessBrush", Brushes.LimeGreen), >= 60 => ResolveBrush("WarningBrush", Brushes.Orange), null => ResolveBrush("NeutralStatusBrush", Brushes.SlateGray), _ => ResolveBrush("CriticalBrush", Brushes.Red) };
    private static Brush MetricBrush(params double?[] values) => values.Any(v => v >= 90) ? ResolveBrush("CriticalBrush", Brushes.Red) : values.Any(v => v >= 75) ? ResolveBrush("WarningBrush", Brushes.Orange) : ResolveBrush("SuccessBrush", Brushes.LimeGreen);
    private static Brush ResolveBrush(string key, Brush fallback) => Application.Current?.TryFindResource(key) as Brush ?? fallback;
}
