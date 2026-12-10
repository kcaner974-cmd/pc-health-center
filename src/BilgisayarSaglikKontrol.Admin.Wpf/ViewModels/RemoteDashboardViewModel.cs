using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using BilgisayarSaglikKontrol.Contracts;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteDashboardViewModel : ViewModelBase, IRemoteEndpointViewModel
{
    private static readonly string[] ObservableProperties =
    [
        nameof(SystemHealth), nameof(SystemHealthStatus), nameof(HealthExplanation),
        nameof(CpuUsage), nameof(CpuStatus), nameof(CpuModel), nameof(CpuCoreText),
        nameof(CpuFrequencyText), nameof(MemoryUsage), nameof(MemoryStatus),
        nameof(MemoryUsedText), nameof(MemoryAvailableText), nameof(DiskUsage),
        nameof(DiskStatus), nameof(DiskReadText), nameof(DiskWriteText),
        nameof(ComputerName), nameof(UserName), nameof(OperatingSystem),
        nameof(WindowsVersion), nameof(TotalMemory), nameof(LastBoot), nameof(Uptime),
        nameof(InternetStatus), nameof(IpAddress), nameof(DnsServer), nameof(DnsStatus),
        nameof(GatewayStatus), nameof(NetworkPing), nameof(LastSpeedTestDate),
        nameof(LastPing), nameof(LastDownload), nameof(LastUpload), nameof(SpeedTestStatus),
        nameof(UpdateStatus), nameof(SecurityStatus), nameof(LastUpdatedAt),
        nameof(ActiveFindingCount), nameof(HasActiveFindings)
    ];

    private EndpointRowViewModel _endpoint;

    public RemoteDashboardViewModel(EndpointRowViewModel endpoint)
    {
        _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        ShowHealthComponentsCommand = new RelayCommand(_ => { });
        ShowActiveFindingsCommand = new RelayCommand(_ => { });
    }

    private EndpointTelemetrySnapshot Telemetry => _endpoint.Status.Telemetry;

    public double? SystemHealth => Telemetry.HealthScore;
    public string SystemHealthStatus => string.IsNullOrWhiteSpace(Telemetry.HealthStatus)
        ? "Bekleniyor"
        : Telemetry.HealthStatus;
    public string HealthExplanation => "Seçilen bilgisayarın Agent üzerinden gönderdiği sağlık verisi.";
    public double? CpuUsage => Telemetry.CpuUsagePercent;
    public string CpuStatus => _endpoint.CpuStatusText;
    public string? CpuModel => Telemetry.ProcessorModel;
    public string? CpuCoreText => Telemetry.PhysicalCoreCount.HasValue || Telemetry.LogicalProcessorCount.HasValue
        ? $"{Telemetry.PhysicalCoreCount?.ToString(CultureInfo.CurrentCulture) ?? "--"} / {Telemetry.LogicalProcessorCount?.ToString(CultureInfo.CurrentCulture) ?? "--"}"
        : null;
    public string? CpuFrequencyText => null;
    public double? MemoryUsage => Telemetry.MemoryUsagePercent;
    public string MemoryStatus => _endpoint.MemoryStatusText;
    public string? MemoryUsedText => FormatBytes(Telemetry.MemoryUsedBytes);
    public string? MemoryAvailableText => FormatBytes(Telemetry.MemoryAvailableBytes);
    public double? DiskUsage => Telemetry.SystemDiskUsagePercent;
    public string DiskStatus => _endpoint.DiskStatusText;
    public string? DiskReadText => null;
    public string? DiskWriteText => null;
    public string ComputerName => Telemetry.ComputerName;
    public string? UserName => Telemetry.LoggedOnUser;
    public string? OperatingSystem => Telemetry.OperatingSystem;
    public string? WindowsVersion => null;
    public string? TotalMemory => FormatBytes(Telemetry.MemoryTotalBytes);
    public string? LastBoot => Telemetry.LastBootTimeUtc?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
    public string? Uptime => FormatUptime(Telemetry.Uptime);
    public string InternetStatus => Telemetry.InternetAvailable switch
    {
        true => "✓ Bağlı",
        false => "✕ Erişim yok",
        null => "-- Bilinmiyor"
    };
    public string? IpAddress => Telemetry.LocalIpAddress;
    public string? DnsServer => Telemetry.DnsServers?.FirstOrDefault();
    public string DnsStatus => FormatAvailability(Telemetry.DnsAvailable, "Çalışıyor", "Başarısız");
    public string GatewayStatus => string.Join(
        " · ",
        new[]
        {
            Telemetry.DefaultGateway,
            FormatAvailability(Telemetry.GatewayAvailable, "Erişilebilir", "Erişim yok")
        }.Where(value => !string.IsNullOrWhiteSpace(value)));
    public string? NetworkPing => Telemetry.GatewayPingMilliseconds is double milliseconds
        ? $"{milliseconds:0.0} ms"
        : null;
    public string? LastSpeedTestDate => null;
    public string? LastPing => null;
    public string? LastDownload => null;
    public string? LastUpload => null;
    public string SpeedTestStatus => "Uzak hız testi verisi henüz alınmıyor.";
    public string UpdateStatus => "Güncelleme telemetrisi bekleniyor.";
    public string? SecurityStatus => null;
    public DateTimeOffset? LastUpdatedAt => Telemetry.TimestampUtc;
    public int ActiveFindingCount => Telemetry.ActiveIssueCount ?? 0;
    public bool HasActiveFindings => ActiveFindingCount > 0;
    public ICommand ShowHealthComponentsCommand { get; }
    public ICommand ShowActiveFindingsCommand { get; }
    public ObservableCollection<object> ActiveFindings { get; } = [];

    public void UpdateEndpoint(EndpointRowViewModel endpoint)
    {
        _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        foreach (string propertyName in ObservableProperties)
        {
            RaisePropertyChanged(propertyName);
        }
    }

    private static string FormatAvailability(bool? available, string success, string failure) => available switch
    {
        true => $"✓ {success}",
        false => $"✕ {failure}",
        null => "-- Bilinmiyor"
    };

    private static string? FormatBytes(ulong? bytes) => bytes.HasValue
        ? string.Format(CultureInfo.CurrentCulture, "{0:N1} GB", bytes.Value / 1_073_741_824D)
        : null;

    private static string? FormatUptime(TimeSpan? uptime)
    {
        if (!uptime.HasValue)
        {
            return null;
        }

        TimeSpan value = uptime.Value;
        return value.Days > 0
            ? $"{value.Days} gün {value.Hours} sa {value.Minutes} dk"
            : $"{value.Hours} sa {value.Minutes} dk";
    }
}
