namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record SystemHealthReport(
    ReportMetadata Metadata,
    SystemInformationSection SystemInformation,
    PerformanceSection Performance,
    MemorySection Memory,
    DiskSection Disks,
    NetworkSection Network,
    SpeedTestSection SpeedTest,
    TemperatureSection Temperature,
    UpdateSection Updates,
    SecuritySection Security,
    SystemHealthSnapshot? Health,
    IReadOnlyList<string> CollectionNotes);

public sealed record ReportMetadata(
    DateTimeOffset CreatedAt,
    string ReportId,
    string? ComputerName,
    string? UserName,
    string? ApplicationVersion);

public sealed record SystemInformationSection(
    string? ComputerName,
    string? UserName,
    string? OperatingSystem,
    string? WindowsVersion,
    string? WindowsBuild,
    string? Architecture,
    string? Manufacturer,
    string? Model,
    string? Baseboard,
    string? BiosManufacturer,
    string? BiosVersion,
    DateTimeOffset? BiosDate,
    string? ProcessorModel,
    uint? PhysicalCoreCount,
    uint? LogicalProcessorCount,
    uint? MaximumClockSpeedMhz,
    ulong? TotalMemoryBytes,
    TimeSpan? Uptime,
    DateTimeOffset? LastBootTime,
    string? NetworkAdapter,
    string? LocalIpv4,
    string? MacAddress);

public sealed record PerformanceSection(
    string? ProcessorModel,
    double? CpuUsagePercent,
    uint? MaximumClockSpeedMhz);

public sealed record MemorySection(
    ulong? TotalBytes,
    ulong? UsedBytes,
    ulong? AvailableBytes,
    double? UsagePercent,
    uint? TotalSlotCount,
    IReadOnlyList<ReportMemoryModule> Modules,
    IReadOnlyList<ReportProcessMemory> TopProcesses);

public sealed record ReportMemoryModule(
    string? Slot,
    ulong? CapacityBytes,
    string? Manufacturer,
    string? PartNumber,
    uint? SpeedMhz,
    uint? ConfiguredSpeedMhz,
    string? MemoryType);

public sealed record ReportProcessMemory(
    string? ProcessName,
    int ProcessCount,
    long WorkingSetBytes,
    double? PercentOfTotalMemory);

public sealed record DiskSection(IReadOnlyList<ReportDisk> Items);

public sealed record ReportDisk(
    string? DriveLetter,
    string? VolumeLabel,
    string? FileSystem,
    string? DriveType,
    string? PhysicalDiskType,
    long? TotalBytes,
    long? UsedBytes,
    long? FreeBytes,
    double? UsagePercent,
    string? Status,
    ReportSeverity Severity,
    bool IsSystemDrive);

public sealed record NetworkSection(
    bool? HasActiveAdapter,
    string? ConnectionType,
    string? AdapterName,
    string? AdapterDescription,
    string? LocalIpv4,
    string? SubnetMask,
    string? DefaultGateway,
    IReadOnlyList<string> DnsServers,
    string? MacAddress,
    double? LinkSpeedMbps,
    bool? DhcpEnabled,
    string? PublicIpAddress,
    IReadOnlyList<ReportNetworkCheck> Checks,
    DateTimeOffset? CheckedAt);

public sealed record ReportNetworkCheck(
    string? Name,
    string? Target,
    NetworkCheckState State,
    TimeSpan? Duration,
    string? ErrorMessage);

public sealed record SpeedTestSection(
    ReportSpeedTest? Latest,
    IReadOnlyList<ReportSpeedTest> History);

public sealed record ReportSpeedTest(
    DateTimeOffset Timestamp,
    double? PingMs,
    double? JitterMs,
    double? DownloadMbps,
    double? UploadMbps,
    double? PacketLossPercent,
    string? InternetServiceProvider,
    string? Server);

public sealed record TemperatureSection(
    DateTimeOffset? Timestamp,
    string? CpuHardware,
    string? GpuHardware,
    double? CpuCelsius,
    double? GpuCelsius,
    double? CpuUsagePercent,
    double? GpuUsagePercent,
    double? CpuClockMhz,
    double? GpuClockMhz,
    TemperatureStatisticsSnapshot CpuStatistics,
    TemperatureStatisticsSnapshot GpuStatistics,
    int SampleCount,
    DateTimeOffset? SessionStartedAt,
    string? StatusMessage,
    string? CpuUnavailableMessage,
    string? GpuUnavailableMessage);

public sealed record UpdateSection(
    WindowsUpdateQueryState State,
    DateTimeOffset? LastCheckedAt,
    int? PendingUpdateCount,
    IReadOnlyList<ReportWindowsUpdate> PendingUpdates,
    string? ErrorMessage,
    string? BiosVersion,
    DateTimeOffset? BiosDate,
    IReadOnlyList<ReportDisplayDriver> DisplayDrivers);

public sealed record ReportWindowsUpdate(
    string? Title,
    string? KbArticle,
    string? Category,
    string? Severity,
    long? MaximumDownloadSizeBytes);

public sealed record ReportDisplayDriver(
    string? Name,
    string? Manufacturer,
    string? InstalledVersion,
    DateTimeOffset? DriverDate);

public sealed record SecuritySection(
    string? Evaluation,
    IReadOnlyList<string> AntivirusProducts,
    SecurityProviderHealth AntivirusHealth,
    bool? DefenderRealtimeProtection,
    bool? DefenderAntivirusEnabled,
    DateTimeOffset? DefenderSignatureUpdatedAt,
    bool? FirewallDomainEnabled,
    bool? FirewallPrivateEnabled,
    bool? FirewallPublicEnabled,
    int? PendingSecurityUpdateCount,
    DateTimeOffset? CheckedAt,
    IReadOnlyList<string> Errors);

public enum ReportSeverity
{
    Unknown,
    Normal,
    Warning,
    High,
    Critical
}
