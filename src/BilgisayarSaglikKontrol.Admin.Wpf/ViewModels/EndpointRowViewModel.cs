using BilgisayarSaglikKontrol.Admin.Wpf.Models;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class EndpointRowViewModel(EndpointStatusDto status)
{
    public EndpointStatusDto Status { get; } = status;

    public string ComputerName => Status.Telemetry.ComputerName;

    public bool Online => Status.Online;

    public string StatusText => Online ? "Çevrimiçi" : "Çevrimdışı";

    public string StatusBrush => Online ? "#25C879" : "#FF9F1C";

    public string LoggedOnUser => Placeholder(Status.Telemetry.LoggedOnUser);

    public string IpAddress => Placeholder(Status.Telemetry.LocalIpAddress);

    public string CpuText => Percent(Status.Telemetry.CpuUsagePercent);

    public double CpuValue => GaugeValue(Status.Telemetry.CpuUsagePercent);

    public string CpuStatusText => MetricStatus(Status.Telemetry.CpuUsagePercent);

    public string CpuAccentBrush => MetricBrush(Status.Telemetry.CpuUsagePercent);

    public string MemoryText => Percent(Status.Telemetry.MemoryUsagePercent);

    public double MemoryValue => GaugeValue(Status.Telemetry.MemoryUsagePercent);

    public string MemoryStatusText => MetricStatus(Status.Telemetry.MemoryUsagePercent);

    public string MemoryAccentBrush => MetricBrush(Status.Telemetry.MemoryUsagePercent);

    public string DiskText => Percent(Status.Telemetry.SystemDiskUsagePercent);

    public double DiskValue => GaugeValue(Status.Telemetry.SystemDiskUsagePercent);

    public string DiskStatusText => MetricStatus(Status.Telemetry.SystemDiskUsagePercent);

    public string DiskAccentBrush => MetricBrush(Status.Telemetry.SystemDiskUsagePercent);

    public string InternetText => Status.Telemetry.InternetAvailable switch
    {
        true => "Bağlı",
        false => "Bağlantı yok",
        null => "Bilinmiyor"
    };

    public string InternetStatusBrush => Status.Telemetry.InternetAvailable switch
    {
        true => "#25C879",
        false => "#EF476F",
        null => "#5F87AA"
    };

    public string LastSeenText => Status.LastSeenUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");

    public string TelemetryTimestampText => Status.Telemetry.TimestampUtc
        .ToLocalTime()
        .ToString("dd.MM.yyyy HH:mm:ss");

    public string ManufacturerModel => string.Join(
        " · ",
        new[] { Status.Telemetry.Manufacturer, Status.Telemetry.Model }
            .Where(value => !string.IsNullOrWhiteSpace(value)));

    public string ProcessorModel => Placeholder(Status.Telemetry.ProcessorModel);

    public string ProcessorCoreText => Status.Telemetry.PhysicalCoreCount.HasValue ||
                                       Status.Telemetry.LogicalProcessorCount.HasValue
        ? $"{NullableNumber(Status.Telemetry.PhysicalCoreCount)} fiziksel · {NullableNumber(Status.Telemetry.LogicalProcessorCount)} mantıksal"
        : "—";

    public string MemoryCapacityText => Capacity(Status.Telemetry.MemoryTotalBytes);

    public string MemoryDetailText => CapacityPair(
        Status.Telemetry.MemoryUsedBytes,
        Status.Telemetry.MemoryAvailableBytes,
        "kullanılıyor",
        "kullanılabilir");

    public string DiskCapacityText => Capacity(Status.Telemetry.SystemDiskTotalBytes);

    public string DiskDetailText => CapacityPair(
        Status.Telemetry.SystemDiskUsedBytes,
        Status.Telemetry.SystemDiskFreeBytes,
        "kullanılıyor",
        "boş");

    public string UptimeText => Status.Telemetry.Uptime is TimeSpan uptime
        ? FormatUptime(uptime)
        : "—";

    public string LastBootText => Status.Telemetry.LastBootTimeUtc is DateTimeOffset lastBoot
        ? lastBoot.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")
        : "—";

    public string DnsServersText => Status.Telemetry.DnsServers is { Count: > 0 } servers
        ? string.Join(", ", servers)
        : "—";

    public string DnsStatusText => Availability(Status.Telemetry.DnsAvailable);

    public string GatewayText => Placeholder(Status.Telemetry.DefaultGateway);

    public string GatewayStatusText => Status.Telemetry.GatewayAvailable switch
    {
        true when Status.Telemetry.GatewayPingMilliseconds is double milliseconds =>
            $"Erişilebilir · {milliseconds:0.#} ms",
        true => "Erişilebilir",
        false => "Erişilemiyor",
        null => "Bilinmiyor"
    };

    public string InternetProbeText => string.IsNullOrWhiteSpace(Status.Telemetry.InternetCheckTarget)
        ? "HTTP doğrulaması bekleniyor"
        : $"HTTP doğrulandı · {Status.Telemetry.InternetCheckTarget}";

    public string OperatingSystem => Placeholder(Status.Telemetry.OperatingSystem);

    public string DomainName => Placeholder(Status.Telemetry.DomainName);

    public string HealthText => Status.Telemetry.HealthScore is int score
        ? $"{score}/100"
        : "—";

    public double HealthValue => Status.Telemetry.HealthScore is int score
        ? Math.Clamp(score, 0, 100)
        : 0D;

    public string HealthStatusText => string.IsNullOrWhiteSpace(Status.Telemetry.HealthStatus)
        ? "Bekleniyor"
        : Status.Telemetry.HealthStatus;

    public string HealthAccentBrush => Status.Telemetry.HealthScore switch
    {
        >= 80 => "#25C879",
        >= 60 => "#FF9F1C",
        >= 40 => "#FF6B35",
        >= 0 => "#EF476F",
        _ => "#5F87AA"
    };

    public string IssueText => Status.Telemetry.ActiveIssueCount is int issueCount
        ? issueCount.ToString()
        : "—";

    public string CriticalIssueText => Status.Telemetry.CriticalIssueCount?.ToString() ?? "—";

    public string WarningIssueText => Status.Telemetry.WarningIssueCount?.ToString() ?? "—";

    public string DataSourceText => $"{ComputerName} Agent telemetrisi · {LastSeenText}";

    private static string Percent(double? value) => value is double number ? $"%{number:0.#}" : "—";

    private static double GaugeValue(double? value) => value.HasValue
        ? Math.Clamp(value.Value, 0D, 100D)
        : 0D;

    private static string MetricStatus(double? value) => value switch
    {
        null => "Veri yok",
        >= 90D => "Kritik",
        >= 75D => "Yüksek",
        >= 60D => "Dikkat",
        _ => "Normal"
    };

    private static string MetricBrush(double? value) => value switch
    {
        null => "#5F87AA",
        >= 90D => "#EF476F",
        >= 75D => "#FF6B35",
        >= 60D => "#FF9F1C",
        _ => "#25C879"
    };

    private static string Placeholder(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;

    private static string NullableNumber(uint? value) => value is > 0 ? value.Value.ToString() : "—";

    private static string Availability(bool? value) => value switch
    {
        true => "Çalışıyor",
        false => "Başarısız",
        null => "Bilinmiyor"
    };

    private static string Capacity(ulong? bytes) => bytes is ulong value ? FormatBytes(value) : "—";

    private static string Capacity(long? bytes) => bytes is long value && value >= 0
        ? FormatBytes((ulong)value)
        : "—";

    private static string CapacityPair(ulong? first, ulong? second, string firstLabel, string secondLabel) =>
        first.HasValue || second.HasValue
            ? $"{Capacity(first)} {firstLabel} · {Capacity(second)} {secondLabel}"
            : "—";

    private static string CapacityPair(long? first, long? second, string firstLabel, string secondLabel) =>
        first.HasValue || second.HasValue
            ? $"{Capacity(first)} {firstLabel} · {Capacity(second)} {secondLabel}"
            : "—";

    private static string FormatBytes(ulong bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024D && unit < units.Length - 1)
        {
            value /= 1024D;
            unit++;
        }

        return $"{value:0.#} {units[unit]}";
    }

    private static string FormatUptime(TimeSpan uptime)
    {
        int totalHours = Math.Max(0, (int)uptime.TotalHours);
        int days = totalHours / 24;
        int hours = totalHours % 24;
        return days > 0 ? $"{days} gün {hours} saat" : $"{hours} saat {uptime.Minutes} dakika";
    }
}
