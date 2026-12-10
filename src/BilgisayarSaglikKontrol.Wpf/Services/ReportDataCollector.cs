using System.Diagnostics;
using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class ReportDataCollector : IReportDataCollector
{
    private static readonly TimeSpan SystemTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan CpuTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan MemoryTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DiskTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan NetworkTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SpeedHistoryTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SecurityTimeout = TimeSpan.FromSeconds(18);
    private static readonly TimeSpan DriverTimeout = TimeSpan.FromSeconds(18);
    private static readonly TimeSpan UpdateRefreshTimeout = TimeSpan.FromSeconds(100);

    private readonly ISystemInformationService _systemInformationService;
    private readonly ICpuPerformanceService _cpuPerformanceService;
    private readonly IMemoryMetricsService _memoryMetricsService;
    private readonly IDiskMetricsService _diskMetricsService;
    private readonly INetworkService _networkService;
    private readonly global::BilgisayarSaglikKontrol.SpeedTestService _speedTestService;
    private readonly ITemperatureSessionManager _temperatureSessionManager;
    private readonly IUpdateOverviewService _updateOverviewService;
    private readonly ISecurityStatusService _securityStatusService;
    private readonly IDisplayDriverService _displayDriverService;
    private readonly IApplicationVersionService _applicationVersionService;
    private readonly ISystemHealthService _systemHealthService;

    public ReportDataCollector(
        ISystemInformationService systemInformationService,
        ICpuPerformanceService cpuPerformanceService,
        IMemoryMetricsService memoryMetricsService,
        IDiskMetricsService diskMetricsService,
        INetworkService networkService,
        global::BilgisayarSaglikKontrol.SpeedTestService speedTestService,
        ITemperatureSessionManager temperatureSessionManager,
        IUpdateOverviewService updateOverviewService,
        ISecurityStatusService securityStatusService,
        IDisplayDriverService displayDriverService,
        IApplicationVersionService applicationVersionService,
        ISystemHealthService systemHealthService)
    {
        _systemInformationService = systemInformationService;
        _cpuPerformanceService = cpuPerformanceService;
        _memoryMetricsService = memoryMetricsService;
        _diskMetricsService = diskMetricsService;
        _networkService = networkService;
        _speedTestService = speedTestService;
        _temperatureSessionManager = temperatureSessionManager;
        _updateOverviewService = updateOverviewService;
        _securityStatusService = securityStatusService;
        _displayDriverService = displayDriverService;
        _applicationVersionService = applicationVersionService;
        _systemHealthService = systemHealthService;
    }

    public async Task<SystemHealthReport> CollectAsync(
        bool refreshUpdateData = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Task<ComponentResult<SystemInformationSnapshot>> systemTask = CaptureAsync(
            "Bilgisayar bilgileri",
            token => _systemInformationService.GetDetailedInformationAsync(token),
            SystemTimeout,
            cancellationToken);
        Task<ComponentResult<double>> cpuTask = CaptureAsync(
            "CPU kullanımı",
            token => _cpuPerformanceService.GetUsagePercentAsync(token),
            CpuTimeout,
            cancellationToken);
        Task<ComponentResult<PhysicalMemoryMetrics>> memoryTask = CaptureAsync(
            "RAM kullanımı",
            token => _memoryMetricsService.GetMetricsAsync(token),
            MemoryTimeout,
            cancellationToken);
        Task<ComponentResult<IReadOnlyList<ProcessMemoryGroup>>> processesTask =
            CaptureAsync(
                "RAM işlem listesi",
                token => _memoryMetricsService.GetTopProcessesAsync(10, token),
                MemoryTimeout,
                cancellationToken);
        Task<ComponentResult<IReadOnlyList<DiskInfo>>> disksTask = CaptureAsync(
            "Disk bilgileri",
            token => _diskMetricsService.GetFixedDrivesAsync(token),
            DiskTimeout,
            cancellationToken);
        Task<ComponentResult<NetworkSnapshot>> networkTask = CaptureAsync(
            "Ağ ve DNS bilgileri",
            token => _networkService.GetSnapshotAsync(refreshUpdateData, token),
            NetworkTimeout,
            cancellationToken);
        Task<ComponentResult<IReadOnlyList<global::BilgisayarSaglikKontrol.SpeedTestResult>>>
            speedTask = CaptureAsync(
                "Hız testi geçmişi",
                token => _speedTestService.LoadHistoryAsync(token),
                SpeedHistoryTimeout,
                cancellationToken);
        Task<ComponentResult<SecurityStatusSnapshot>> securityTask = CaptureAsync(
            "Güvenlik bilgileri",
            token => _securityStatusService.GetStatusAsync(token),
            SecurityTimeout,
            cancellationToken);
        Task<ComponentResult<IReadOnlyList<DriverInformation>>> driversTask =
            CaptureAsync(
                "Ekran kartı sürücüleri",
                token => _displayDriverService.GetInstalledDriversAsync(token),
                DriverTimeout,
                cancellationToken);
        Task<ComponentResult<UpdateOverview>> updateTask = refreshUpdateData
            ? CaptureAsync(
                "Windows Update",
                token => _updateOverviewService.RefreshAsync(token),
                UpdateRefreshTimeout,
                cancellationToken)
            : Task.FromResult(
                new ComponentResult<UpdateOverview>(
                    _updateOverviewService.Current,
                    null,
                    _updateOverviewService.Current is not null));

        await Task.WhenAll(
                systemTask,
                cpuTask,
                memoryTask,
                processesTask,
                disksTask,
                networkTask,
                speedTask,
                securityTask,
                driversTask,
                updateTask)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        ComponentResult<SystemInformationSnapshot> system = await systemTask;
        ComponentResult<double> cpu = await cpuTask;
        ComponentResult<PhysicalMemoryMetrics> memory = await memoryTask;
        ComponentResult<IReadOnlyList<ProcessMemoryGroup>> processes =
            await processesTask;
        ComponentResult<IReadOnlyList<DiskInfo>> disks = await disksTask;
        ComponentResult<NetworkSnapshot> network = await networkTask;
        ComponentResult<IReadOnlyList<global::BilgisayarSaglikKontrol.SpeedTestResult>>
            speed = await speedTask;
        ComponentResult<SecurityStatusSnapshot> security = await securityTask;
        ComponentResult<IReadOnlyList<DriverInformation>> drivers = await driversTask;
        ComponentResult<UpdateOverview> update = await updateTask;

        UpdateOverview? overview = update.Value ?? _updateOverviewService.Current;
        SecurityStatusSnapshot? securitySnapshot = MergeSecurity(
            security.Value,
            overview?.SecurityStatus);
        IReadOnlyList<DriverInformation> displayDrivers =
            drivers.Value ?? overview?.DisplayAdapters ?? [];
        ApplicationVersionInfo applicationVersion =
            _applicationVersionService.GetCurrentVersion();
        DateTimeOffset createdAt = DateTimeOffset.Now;

        var notes = new List<string>();
        AddNote(notes, system.Error);
        AddNote(notes, cpu.Error);
        AddNote(notes, memory.Error);
        AddNote(notes, processes.Error);
        AddNote(notes, disks.Error);
        AddNote(notes, network.Error);
        AddNote(notes, speed.Error);
        AddNote(notes, security.Error);
        AddNote(notes, drivers.Error);
        AddNote(notes, update.Error);

        return new SystemHealthReport(
            CreateMetadata(createdAt, system.Value, applicationVersion),
            CreateSystemSection(system.Value),
            new PerformanceSection(
                system.Value?.ProcessorModel,
                cpu.Succeeded ? cpu.Value : (double?)null,
                system.Value?.MaximumClockSpeedMhz),
            CreateMemorySection(
                memory.Succeeded
                    ? memory.Value
                    : (PhysicalMemoryMetrics?)null,
                system.Value,
                processes.Value),
            CreateDiskSection(disks.Value),
            CreateNetworkSection(network.Value),
            CreateSpeedTestSection(speed.Value),
            CreateTemperatureSection(_temperatureSessionManager.Current),
            CreateUpdateSection(overview, system.Value, displayDrivers),
            CreateSecuritySection(securitySnapshot),
            _systemHealthService.Current,
            notes);
    }

    private static ReportMetadata CreateMetadata(
        DateTimeOffset createdAt,
        SystemInformationSnapshot? system,
        ApplicationVersionInfo applicationVersion) =>
        new(
            createdAt,
            $"BSK-{createdAt:yyyyMMdd-HHmmss}",
            system?.Summary.ComputerName ?? Environment.MachineName,
            JoinUser(system?.UserDomain, system?.UserName),
            applicationVersion.DisplayVersion);

    private static SystemInformationSection CreateSystemSection(
        SystemInformationSnapshot? value) =>
        new(
            value?.Summary.ComputerName,
            JoinUser(value?.UserDomain, value?.UserName),
            value?.Summary.OperatingSystemName,
            value?.Summary.WindowsVersion,
            value?.Summary.WindowsBuild,
            value?.SystemArchitecture,
            value?.SystemManufacturer,
            value?.SystemModel,
            JoinNonEmpty(value?.BaseboardManufacturer, value?.BaseboardModel),
            value?.BiosManufacturer,
            value?.BiosVersion,
            value?.BiosReleaseDate,
            value?.ProcessorModel,
            value?.PhysicalCoreCount,
            value?.LogicalProcessorCount,
            value?.MaximumClockSpeedMhz,
            value?.TotalMemoryBytes,
            value?.Summary.Uptime,
            value?.Summary.LastBootTime,
            value?.NetworkAdapterName,
            value?.LocalIpv4Address,
            value?.MacAddress);

    private static MemorySection CreateMemorySection(
        PhysicalMemoryMetrics? memory,
        SystemInformationSnapshot? system,
        IReadOnlyList<ProcessMemoryGroup>? processes) =>
        new(
            memory?.TotalBytes,
            memory?.UsedBytes,
            memory?.AvailableBytes,
            memory?.UsagePercent,
            system?.TotalMemorySlotCount,
            system?.MemoryModules.Select(module => new ReportMemoryModule(
                    module.Slot,
                    module.CapacityBytes,
                    module.Manufacturer,
                    module.PartNumber,
                    module.SpeedMhz,
                    module.ConfiguredSpeedMhz,
                    module.MemoryType))
                .ToArray() ?? [],
            processes?.Select(process => new ReportProcessMemory(
                    process.ProcessName,
                    process.ProcessCount,
                    process.WorkingSetBytes,
                    process.PercentOfTotalMemory))
                .ToArray() ?? []);

    private static DiskSection CreateDiskSection(
        IReadOnlyList<DiskInfo>? disks) =>
        new(disks?.Select(disk =>
        {
            DashboardMetricState state = DashboardMetricStatusPolicy.EvaluateDisk(
                disk.UsagePercent);
            return new ReportDisk(
                disk.DriveLetter,
                disk.VolumeLabel,
                disk.FileSystem,
                disk.DriveType,
                disk.PhysicalDiskType,
                disk.TotalBytes,
                disk.UsedBytes,
                disk.FreeBytes,
                disk.UsagePercent,
                state.StatusText,
                MapSeverity(state.Severity),
                disk.IsSystemDrive);
        }).ToArray() ?? []);

    private static NetworkSection CreateNetworkSection(NetworkSnapshot? network) =>
        new(
            network?.HasActiveAdapter,
            network?.ConnectionType,
            network?.AdapterName,
            network?.AdapterDescription,
            network?.LocalIPv4,
            network?.SubnetMask,
            network?.DefaultGateway,
            network?.DnsServers ?? [],
            network?.MacAddress,
            network?.LinkSpeedMbps,
            network?.IsDhcpEnabled,
            network?.PublicIpAddress,
            network is null
                ? []
                : new[]
                {
                    MapNetworkCheck(network.GatewayCheck),
                    MapNetworkCheck(network.DnsCheck),
                    MapNetworkCheck(network.InternetCheck),
                    MapNetworkCheck(network.PingCheck)
                },
            network?.Timestamp);

    private static SpeedTestSection CreateSpeedTestSection(
        IReadOnlyList<global::BilgisayarSaglikKontrol.SpeedTestResult>? history)
    {
        ReportSpeedTest[] values = history?
            .OrderByDescending(item => item.TestDate)
            .Take(10)
            .Select(item => new ReportSpeedTest(
                new DateTimeOffset(item.TestDate),
                item.PingMs,
                item.JitterMs,
                item.DownloadMbps,
                item.UploadMbps,
                item.PacketLossPercent,
                Clean(item.InternetServiceProvider),
                Clean(item.Server)))
            .ToArray() ?? [];
        return new SpeedTestSection(values.FirstOrDefault(), values);
    }

    private static TemperatureSection CreateTemperatureSection(
        TemperatureSessionSnapshot session)
    {
        global::BilgisayarSaglikKontrol.TemperatureSnapshot? sensor =
            session.SensorSnapshot;
        return new TemperatureSection(
            sensor?.Timestamp,
            Clean(sensor?.CpuHardware),
            Clean(sensor?.GpuHardware),
            sensor?.CpuCelsius,
            sensor?.GpuCelsius,
            session.CpuUsagePercent,
            sensor?.GpuUsagePercent,
            sensor?.CpuClockMhz,
            sensor?.GpuClockMhz,
            session.CpuStatistics,
            session.GpuStatistics,
            session.SampleCount,
            session.SessionStartedAt,
            session.StatusMessage,
            sensor?.CpuCelsius.HasValue == true
                ? null
                : "CPU sıcaklık sensörü mevcut yetkilerle okunamadı.",
            sensor?.GpuCelsius.HasValue == true
                ? null
                : "GPU sıcaklık sensörü verisi bulunmuyor.");
    }

    private static UpdateSection CreateUpdateSection(
        UpdateOverview? overview,
        SystemInformationSnapshot? system,
        IReadOnlyList<DriverInformation> drivers)
    {
        WindowsUpdateScanResult? windows = overview?.WindowsUpdate;
        return new UpdateSection(
            windows?.State ?? WindowsUpdateQueryState.NotChecked,
            windows?.CheckedAt,
            windows?.PendingUpdateCount,
            windows?.PendingUpdates.Select(item => new ReportWindowsUpdate(
                    item.Title,
                    FormatKb(item.KbArticleIds),
                    item.Category,
                    item.Severity,
                    item.MaximumDownloadSizeBytes))
                .ToArray() ?? [],
            windows?.ErrorMessage,
            system?.BiosVersion ?? overview?.BiosVersion,
            system?.BiosReleaseDate ?? overview?.BiosDate,
            drivers.Select(driver => new ReportDisplayDriver(
                    driver.Name,
                    driver.Manufacturer,
                    driver.DriverVersion,
                    driver.DriverDate))
                .ToArray());
    }

    private static SecuritySection CreateSecuritySection(
        SecurityStatusSnapshot? security)
    {
        if (security is null)
        {
            return new SecuritySection(
                "Kontrol Edilemedi",
                [],
                SecurityProviderHealth.Unavailable,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                []);
        }

        SecurityEvaluation evaluation = SecurityStatusPolicy.Evaluate(security);
        return new SecuritySection(
            evaluation.StatusText,
            security.AntivirusProducts
                .Select(product => Clean(product.Name))
                .Where(name => name is not null)
                .Cast<string>()
                .ToArray(),
            security.AntivirusHealth,
            security.DefenderRealtimeProtection,
            security.DefenderAntivirusEnabled,
            security.DefenderSignatureUpdatedAt,
            security.FirewallDomainEnabled,
            security.FirewallPrivateEnabled,
            security.FirewallPublicEnabled,
            security.PendingSecurityUpdateCount,
            security.LastCheckedAt,
            new[]
                {
                    security.AntivirusError,
                    security.FirewallError,
                    security.DefenderError
                }
                .Where(error => !string.IsNullOrWhiteSpace(error))
                .Cast<string>()
                .ToArray());
    }

    private static SecurityStatusSnapshot? MergeSecurity(
        SecurityStatusSnapshot? current,
        SecurityStatusSnapshot? cached)
    {
        if (current is null)
        {
            return cached;
        }

        return current with
        {
            PendingSecurityUpdateCount =
                cached?.PendingSecurityUpdateCount ??
                current.PendingSecurityUpdateCount
        };
    }

    private static ReportNetworkCheck MapNetworkCheck(NetworkCheckResult value) =>
        new(
            value.TestType,
            value.Target,
            value.State,
            value.Duration,
            value.ErrorMessage);

    private static ReportSeverity MapSeverity(DashboardMetricSeverity severity) =>
        severity switch
        {
            DashboardMetricSeverity.NormalBlue or
                DashboardMetricSeverity.NormalGreen => ReportSeverity.Normal,
            DashboardMetricSeverity.Warning => ReportSeverity.Warning,
            DashboardMetricSeverity.High => ReportSeverity.High,
            DashboardMetricSeverity.Critical => ReportSeverity.Critical,
            _ => ReportSeverity.Unknown
        };

    private static async Task<ComponentResult<T>> CaptureAsync<T>(
        string componentName,
        Func<CancellationToken, Task<T>> operation,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCancellation = CancellationTokenSource
                .CreateLinkedTokenSource(cancellationToken);
            timeoutCancellation.CancelAfter(timeout);
            T value = await operation(timeoutCancellation.Token)
                .ConfigureAwait(false);
            return new ComponentResult<T>(value, null, true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            string message =
                $"{componentName} {timeout.TotalSeconds:0} saniye içinde alınamadı.";
            LogCollectionFailure(componentName, message, null);
            return new ComponentResult<T>(default, message, false);
        }
        catch (Exception exception)
        {
            string message = $"{componentName} alınamadı: {exception.Message}";
            LogCollectionFailure(componentName, message, exception);
            return new ComponentResult<T>(default, message, false);
        }
    }

    private static void LogCollectionFailure(
        string component,
        string message,
        Exception? exception)
    {
        string detail = exception is null
            ? $"Rapor veri toplama hatası ({component}): {message}"
            : $"Rapor veri toplama hatası ({component}): {exception}";
        Debug.WriteLine(detail);
        Trace.TraceWarning(detail);
    }

    private static void AddNote(ICollection<string> notes, string? note)
    {
        if (!string.IsNullOrWhiteSpace(note) && !notes.Contains(note))
        {
            notes.Add(note);
        }
    }

    private static string? FormatKb(IReadOnlyList<string> articles)
    {
        string result = string.Join(
            ", ",
            articles.Select(article => article.StartsWith(
                    "KB",
                    StringComparison.OrdinalIgnoreCase)
                ? article
                : $"KB{article}"));
        return Clean(result);
    }

    private static string? JoinUser(string? domain, string? user) =>
        string.IsNullOrWhiteSpace(user)
            ? null
            : string.IsNullOrWhiteSpace(domain)
                ? user
                : $"{domain}\\{user}";

    private static string? JoinNonEmpty(params string?[] values)
    {
        string result = string.Join(
            " / ",
            values.Where(value => !string.IsNullOrWhiteSpace(value)));
        return Clean(result);
    }

    private static string? Clean(string? value)
    {
        string? result = value?.Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private sealed record ComponentResult<T>(
        T? Value,
        string? Error,
        bool Succeeded);
}
