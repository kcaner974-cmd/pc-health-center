using System.Diagnostics;
using BilgisayarSaglikKontrol;
using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class DashboardService : IDashboardService, IDisposable
{
    private static readonly TimeSpan DiskRefreshInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan UpdateRefreshInterval = TimeSpan.FromMinutes(15);
    private readonly ICpuPerformanceService _cpuPerformanceService;
    private readonly IMemoryMetricsService _memoryMetricsService;
    private readonly IDiskMetricsService _diskMetricsService;
    private readonly IDiskPerformanceService _diskPerformanceService;
    private readonly ISystemInformationService _systemInformationService;
    private readonly INetworkService _networkService;
    private readonly SpeedTestService _speedTestService;
    private readonly ITemperatureSessionManager _temperatureSessionManager;
    private readonly IUpdateOverviewService _updateOverviewService;
    private readonly SemaphoreSlim _snapshotLock = new(1, 1);
    private readonly SemaphoreSlim _diskRefreshLock = new(1, 1);
    private readonly SemaphoreSlim _systemInfoRefreshLock = new(1, 1);
    private readonly SemaphoreSlim _speedHistoryRefreshLock = new(1, 1);
    private DiskInfo? _cachedSystemDisk;
    private SystemInformationSnapshot? _cachedSystemInfo;
    private SpeedTestResult? _cachedLatestSpeedTest;
    private DateTimeOffset _nextDiskRefreshUtc;
    private DateTimeOffset _nextUpdateRefreshUtc;
    private int _speedRefreshRequested = 1;
    private bool _systemInfoRefreshAttempted;
    private bool _disposed;

    public DashboardService(
        ICpuPerformanceService cpuPerformanceService,
        IMemoryMetricsService memoryMetricsService,
        IDiskMetricsService diskMetricsService,
        IDiskPerformanceService diskPerformanceService,
        ISystemInformationService systemInformationService,
        INetworkService networkService,
        SpeedTestService speedTestService,
        ITemperatureSessionManager temperatureSessionManager,
        IUpdateOverviewService updateOverviewService)
    {
        _cpuPerformanceService = cpuPerformanceService ?? throw new ArgumentNullException(nameof(cpuPerformanceService));
        _memoryMetricsService = memoryMetricsService ?? throw new ArgumentNullException(nameof(memoryMetricsService));
        _diskMetricsService = diskMetricsService ?? throw new ArgumentNullException(nameof(diskMetricsService));
        _diskPerformanceService = diskPerformanceService ?? throw new ArgumentNullException(nameof(diskPerformanceService));
        _systemInformationService = systemInformationService ?? throw new ArgumentNullException(nameof(systemInformationService));
        _networkService = networkService ?? throw new ArgumentNullException(nameof(networkService));
        _speedTestService = speedTestService ?? throw new ArgumentNullException(nameof(speedTestService));
        _temperatureSessionManager = temperatureSessionManager ?? throw new ArgumentNullException(nameof(temperatureSessionManager));
        _updateOverviewService = updateOverviewService ?? throw new ArgumentNullException(nameof(updateOverviewService));
    }

    public void BeginSession()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Interlocked.Exchange(ref _speedRefreshRequested, 1);
        EnsureUpdateRefreshStarted();
    }

    public async Task<DashboardSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _snapshotLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureUpdateRefreshStarted();

            Task<double?> cpuTask = ReadCpuAsync(cancellationToken);
            Task<double?> cpuFrequencyTask = ReadCpuFrequencyAsync(cancellationToken);
            Task<PhysicalMemoryMetrics?> memoryTask = ReadMemoryAsync(cancellationToken);
            Task<DiskInfo?> diskTask = ReadSystemDiskAsync(cancellationToken);
            Task<DiskPerformanceMetrics?> diskPerformanceTask =
                ReadDiskPerformanceAsync(cancellationToken);
            Task<SystemSummary?> systemSummaryTask = ReadSystemSummaryAsync(cancellationToken);
            Task<SystemInformationSnapshot?> systemInfoTask = ReadSystemInformationAsync(cancellationToken);
            Task<NetworkSnapshot?> networkTask = ReadNetworkAsync(cancellationToken);
            Task<SpeedTestResult?> speedTestTask = ReadLatestSpeedTestAsync(cancellationToken);

            await Task.WhenAll(cpuTask, cpuFrequencyTask, memoryTask, diskTask,
                    diskPerformanceTask, systemSummaryTask, systemInfoTask,
                    networkTask, speedTestTask)
                .ConfigureAwait(false);

            PhysicalMemoryMetrics? memory = await memoryTask.ConfigureAwait(false);
            DiskInfo? disk = await diskTask.ConfigureAwait(false);
            SystemSummary? systemSummary = await systemSummaryTask.ConfigureAwait(false);
            SystemInformationSnapshot? systemInfo = await systemInfoTask.ConfigureAwait(false);
            DiskPerformanceMetrics? diskPerformance =
                await diskPerformanceTask.ConfigureAwait(false);
            NetworkSnapshot? network = await networkTask.ConfigureAwait(false);
            SpeedTestResult? speedTest = await speedTestTask.ConfigureAwait(false);
            UpdateOverview? update = _updateOverviewService.Current;
            TemperatureSessionSnapshot temperature = _temperatureSessionManager.Current;
            SystemSummary? summary = systemSummary ?? systemInfo?.Summary;
            string? securityStatus = update is null
                ? null
                : SecurityStatusPolicy.Evaluate(update.SecurityStatus).StatusText;

            return new DashboardSnapshot(
                DateTimeOffset.Now,
                await cpuTask.ConfigureAwait(false),
                await cpuFrequencyTask.ConfigureAwait(false),
                systemInfo?.PhysicalCoreCount,
                systemInfo?.LogicalProcessorCount,
                memory?.UsagePercent,
                memory?.UsedBytes,
                memory?.AvailableBytes,
                memory?.TotalBytes,
                disk?.UsagePercent,
                disk?.UsedBytes,
                disk?.FreeBytes,
                disk?.TotalBytes,
                diskPerformance?.ActivityPercent,
                diskPerformance?.ReadBytesPerSecond,
                diskPerformance?.WriteBytesPerSecond,
                summary?.ComputerName,
                systemInfo?.UserName,
                summary?.OperatingSystemName,
                summary?.WindowsVersion,
                summary?.WindowsBuild,
                systemInfo?.ProcessorModel,
                summary?.Uptime,
                summary?.LastBootTime,
                network?.LocalIPv4,
                network?.DnsServers ?? [],
                network?.HasActiveAdapter,
                network?.InternetAvailable,
                network?.DnsResolutionSuccessful,
                network?.GatewayReachable,
                network?.InternetCheck.State,
                network?.DnsCheck.State,
                network?.GatewayCheck.State,
                network?.PingCheck.State,
                network?.PingMilliseconds,
                network?.Timestamp,
                network?.DnsCheck.Target,
                network?.DnsCheck.ErrorMessage,
                network?.GatewayCheck.Target,
                network?.GatewayCheck.ErrorMessage,
                network?.InternetCheck.Target,
                network?.InternetCheck.ErrorMessage,
                speedTest?.TestDate,
                speedTest?.DownloadMbps,
                speedTest?.UploadMbps,
                speedTest?.PingMs,
                speedTest?.PacketLossPercent,
                temperature.SensorSnapshot?.CpuCelsius,
                temperature.SensorSnapshot?.GpuCelsius,
                temperature.SensorSnapshot?.Timestamp,
                update?.WindowsUpdateStatus,
                update?.PendingUpdateCount,
                securityStatus,
                update?.SecurityStatus)
            {
                PendingUpdateMayRequireRestart = update?.WindowsUpdate.State == WindowsUpdateQueryState.Succeeded
                    ? update.WindowsUpdate.PendingUpdates.Any(item => item.MayRequireRestart == true)
                    : null
            };
        }
        finally
        {
            _snapshotLock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_diskPerformanceService is IDisposable disposable) disposable.Dispose();
        _snapshotLock.Dispose();
        _diskRefreshLock.Dispose();
        _systemInfoRefreshLock.Dispose();
        _speedHistoryRefreshLock.Dispose();
    }

    private void EnsureUpdateRefreshStarted()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        UpdateOverview? current = _updateOverviewService.Current;
        if (current is not null && now < _nextUpdateRefreshUtc) return;
        _nextUpdateRefreshUtc = now + UpdateRefreshInterval;
        _updateOverviewService.EnsureRefreshStarted();
    }

    private async Task<double?> ReadCpuAsync(CancellationToken token) =>
        await ReadSafelyAsync("CPU", () => _cpuPerformanceService.GetUsagePercentAsync(token), token).ConfigureAwait(false);

    private async Task<double?> ReadCpuFrequencyAsync(CancellationToken token) =>
        await ReadSafelyAsync(
                "CPU frekansı",
                () => Task.FromResult(_cpuPerformanceService.GetCurrentFrequencyMhz()),
                token)
            .ConfigureAwait(false);

    private async Task<PhysicalMemoryMetrics?> ReadMemoryAsync(CancellationToken token) =>
        await ReadSafelyAsync("RAM", () => _memoryMetricsService.GetMetricsAsync(token), token).ConfigureAwait(false);

    private async Task<DiskPerformanceMetrics?> ReadDiskPerformanceAsync(
        CancellationToken token) =>
        await ReadSafelyAsync(
                "C: disk performansı",
                () => _diskPerformanceService.GetMetricsAsync(token),
                token)
            .ConfigureAwait(false);

    private async Task<NetworkSnapshot?> ReadNetworkAsync(CancellationToken token) =>
        await ReadSafelyAsync("internet bağlantısı", () => _networkService.GetSnapshotAsync(false, token), token).ConfigureAwait(false);

    private async Task<SystemSummary?> ReadSystemSummaryAsync(CancellationToken token) =>
        await ReadSafelyAsync("sistem özeti", () => _systemInformationService.GetSummaryAsync(token), token).ConfigureAwait(false);

    private async Task<DiskInfo?> ReadSystemDiskAsync(CancellationToken token)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (_cachedSystemDisk is not null && now < _nextDiskRefreshUtc) return _cachedSystemDisk;
        await _diskRefreshLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            now = DateTimeOffset.UtcNow;
            if (_cachedSystemDisk is not null && now < _nextDiskRefreshUtc) return _cachedSystemDisk;
            DiskInfo? result = await ReadSafelyAsync("sistem diski", () => _diskMetricsService.GetSystemDriveAsync(token), token).ConfigureAwait(false);
            if (result is not null) _cachedSystemDisk = result;
            _nextDiskRefreshUtc = now + DiskRefreshInterval;
            return _cachedSystemDisk;
        }
        finally { _diskRefreshLock.Release(); }
    }

    private async Task<SystemInformationSnapshot?> ReadSystemInformationAsync(CancellationToken token)
    {
        if (_cachedSystemInfo is not null || _systemInfoRefreshAttempted) return _cachedSystemInfo;
        await _systemInfoRefreshLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (_cachedSystemInfo is not null || _systemInfoRefreshAttempted) return _cachedSystemInfo;
            _cachedSystemInfo = await ReadSafelyAsync("sistem bilgileri", () => _systemInformationService.GetDetailedInformationAsync(token), token).ConfigureAwait(false);
            _systemInfoRefreshAttempted = true;
            return _cachedSystemInfo;
        }
        finally { _systemInfoRefreshLock.Release(); }
    }

    private async Task<SpeedTestResult?> ReadLatestSpeedTestAsync(CancellationToken token)
    {
        if (Volatile.Read(ref _speedRefreshRequested) == 0)
            return _cachedLatestSpeedTest;

        await _speedHistoryRefreshLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (Interlocked.Exchange(ref _speedRefreshRequested, 0) == 0)
                return _cachedLatestSpeedTest;
            IReadOnlyList<SpeedTestResult>? history = await ReadSafelyAsync(
                "son hız testi", () => _speedTestService.LoadHistoryAsync(token), token).ConfigureAwait(false);
            if (history is not null)
                _cachedLatestSpeedTest = history.OrderByDescending(result => result.TestDate).FirstOrDefault();
            return _cachedLatestSpeedTest;
        }
        finally { _speedHistoryRefreshLock.Release(); }
    }

    private static async Task<T?> ReadSafelyAsync<T>(string metricName, Func<Task<T>> read, CancellationToken token)
    {
        try { return await read().ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            string message = $"Dashboard {metricName} metriği okunamadı: {exception}";
            Debug.WriteLine(message);
            Trace.TraceError(message);
            return default;
        }
    }
}
