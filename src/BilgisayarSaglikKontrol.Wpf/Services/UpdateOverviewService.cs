using System.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class UpdateOverviewService : IUpdateOverviewService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan SystemInformationTimeout =
        TimeSpan.FromSeconds(20);

    private readonly IWindowsUpdateService _windowsUpdateService;
    private readonly ISystemInformationService _systemInformationService;
    private readonly IDisplayDriverService _displayDriverService;
    private readonly ISecurityStatusService _securityStatusService;
    private readonly IApplicationVersionService _applicationVersionService;
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private readonly object _sync = new();
    private readonly Dictionary<UpdateOverviewSection, UpdateOverviewProgress> _currentProgress = [];
    private Task<UpdateOverview>? _activeRefresh;
    private UpdateOverview? _current;
    private bool _disposed;

    public UpdateOverviewService(
        IWindowsUpdateService windowsUpdateService,
        ISystemInformationService systemInformationService,
        IDisplayDriverService displayDriverService,
        ISecurityStatusService securityStatusService,
        IApplicationVersionService applicationVersionService)
    {
        _windowsUpdateService = windowsUpdateService
            ?? throw new ArgumentNullException(nameof(windowsUpdateService));
        _systemInformationService = systemInformationService
            ?? throw new ArgumentNullException(nameof(systemInformationService));
        _displayDriverService = displayDriverService
            ?? throw new ArgumentNullException(nameof(displayDriverService));
        _securityStatusService = securityStatusService
            ?? throw new ArgumentNullException(nameof(securityStatusService));
        _applicationVersionService = applicationVersionService
            ?? throw new ArgumentNullException(nameof(applicationVersionService));
    }

    public UpdateOverview? Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    public bool IsCurrentCacheFresh
    {
        get
        {
            lock (_sync)
            {
                return IsCurrentCacheFreshCore();
            }
        }
    }

    public IReadOnlyList<UpdateOverviewProgress> CurrentProgress
    {
        get
        {
            lock (_sync)
            {
                return _currentProgress.Values
                    .OrderBy(progress => progress.Section)
                    .ToArray();
            }
        }
    }

    public int CompletedSectionCount
    {
        get
        {
            lock (_sync)
            {
                return _currentProgress.Values.Count(progress =>
                    progress.State is UpdateOverviewSectionState.Completed or
                        UpdateOverviewSectionState.Failed);
            }
        }
    }

    public event EventHandler<UpdateOverviewProgress>? ProgressAvailable;

    public void EnsureRefreshStarted()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Task<UpdateOverview>? operation = null;
        lock (_sync)
        {
            if (!IsCurrentCacheFreshCore())
            {
                operation = GetOrStartRefreshCore();
            }
        }

        if (operation is not null)
        {
            _ = ObserveBackgroundRefreshAsync(operation);
        }
    }

    public async Task<UpdateOverview> RefreshAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Task<UpdateOverview> operation;
        lock (_sync)
        {
            operation = GetOrStartRefreshCore();
        }

        return await operation.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<UpdateOverview> GetCurrentOrRefreshAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Task<UpdateOverview>? operation = null;
        lock (_sync)
        {
            if (IsCurrentCacheFreshCore())
            {
                return _current!;
            }

            operation = GetOrStartRefreshCore();
        }

        return await operation.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _lifetimeCancellation.Cancel();
        _lifetimeCancellation.Dispose();
    }

    private Task<UpdateOverview> GetOrStartRefreshCore()
    {
        if (_activeRefresh is null || _activeRefresh.IsCompleted)
        {
            _currentProgress.Clear();
            _activeRefresh = Task.Run(
                () => RefreshCoreAsync(_lifetimeCancellation.Token),
                CancellationToken.None);
        }

        return _activeRefresh;
    }

    private bool IsCurrentCacheFreshCore() =>
        _current is not null &&
        DateTimeOffset.UtcNow - _current.Timestamp.ToUniversalTime() < CacheDuration;

    private async Task<UpdateOverview> RefreshCoreAsync(
        CancellationToken cancellationToken)
    {
        Task<WindowsUpdateScanResult> windowsTask =
            _windowsUpdateService.ScanAsync(cancellationToken);
        Task<ComponentResult<SystemInformationSnapshot>> systemTask =
            CaptureAsync(
                () => _systemInformationService
                    .GetDetailedInformationAsync(cancellationToken)
                    .WaitAsync(SystemInformationTimeout, cancellationToken),
                "BIOS ve sistem bilgileri",
                cancellationToken);
        Task<ComponentResult<IReadOnlyList<DriverInformation>>> driversTask =
            CaptureAsync(
                () => _displayDriverService
                    .GetInstalledDriversAsync(cancellationToken),
                "Ekran kartı sürücü bilgileri",
                cancellationToken);
        Task<ComponentResult<SecurityStatusSnapshot>> securityTask =
            CaptureAsync(
                () => _securityStatusService.GetStatusAsync(cancellationToken),
                "Güvenlik durumu",
                cancellationToken);

        PublishCheckingStates();

        WindowsUpdateScanResult? windows = null;
        ComponentResult<SystemInformationSnapshot>? system = null;
        ComponentResult<IReadOnlyList<DriverInformation>>? drivers = null;
        ComponentResult<SecurityStatusSnapshot>? security = null;
        var pending = new List<Task>
        {
            windowsTask,
            systemTask,
            driversTask,
            securityTask
        };

        while (pending.Count > 0)
        {
            Task completed = await Task.WhenAny(pending).ConfigureAwait(false);
            pending.Remove(completed);
            cancellationToken.ThrowIfCancellationRequested();

            if (ReferenceEquals(completed, windowsTask))
            {
                windows = await windowsTask.ConfigureAwait(false);
                PublishProgress(new UpdateOverviewProgress(
                    UpdateOverviewSection.WindowsUpdates,
                    windows.State == WindowsUpdateQueryState.Failed
                        ? UpdateOverviewSectionState.Failed
                        : UpdateOverviewSectionState.Completed,
                    DateTimeOffset.Now,
                    WindowsUpdate: windows));

                if (security is not null)
                {
                    PublishSecurityProgress(security, windows);
                }

                continue;
            }

            if (ReferenceEquals(completed, systemTask))
            {
                system = await systemTask.ConfigureAwait(false);
                PublishProgress(new UpdateOverviewProgress(
                    UpdateOverviewSection.SystemInformation,
                    system.Error is null
                        ? UpdateOverviewSectionState.Completed
                        : UpdateOverviewSectionState.Failed,
                    DateTimeOffset.Now,
                    SystemInformation: system.Value,
                    SystemInformationError: system.Error));
                continue;
            }

            if (ReferenceEquals(completed, driversTask))
            {
                drivers = await driversTask.ConfigureAwait(false);
                PublishProgress(new UpdateOverviewProgress(
                    UpdateOverviewSection.DisplayDrivers,
                    drivers.Error is null
                        ? UpdateOverviewSectionState.Completed
                        : UpdateOverviewSectionState.Failed,
                    DateTimeOffset.Now,
                    DisplayDrivers: drivers.Value ?? [],
                    DisplayDriverError: drivers.Error));
                continue;
            }

            security = await securityTask.ConfigureAwait(false);
            PublishSecurityProgress(security, windows);
        }

        cancellationToken.ThrowIfCancellationRequested();

        WindowsUpdateScanResult completedWindows = windows
            ?? throw new InvalidOperationException("Windows Update sonucu eksik.");
        ComponentResult<SystemInformationSnapshot> completedSystem = system
            ?? throw new InvalidOperationException("Sistem bilgisi sonucu eksik.");
        ComponentResult<IReadOnlyList<DriverInformation>> completedDrivers = drivers
            ?? throw new InvalidOperationException("Sürücü bilgisi sonucu eksik.");
        ComponentResult<SecurityStatusSnapshot> completedSecurity = security
            ?? throw new InvalidOperationException("Güvenlik bilgisi sonucu eksik.");

        int? pendingSecurityUpdates =
            completedWindows.State == WindowsUpdateQueryState.Succeeded
                ? completedWindows.PendingUpdates.Count(IsSecurityUpdate)
                : null;
        SecurityStatusSnapshot securitySnapshot =
            (completedSecurity.Value ?? CreateUnavailableSecuritySnapshot(completedSecurity.Error)) with
            {
                PendingSecurityUpdateCount = pendingSecurityUpdates
            };

        var overview = new UpdateOverview(
            completedWindows,
            completedSystem.Value,
            completedDrivers.Value ?? [],
            _applicationVersionService.GetCurrentVersion(),
            securitySnapshot,
            DateTimeOffset.Now,
            completedSystem.Error,
            completedDrivers.Error);
        lock (_sync)
        {
            _current = overview;
        }
        return overview;
    }

    private void PublishSecurityProgress(
        ComponentResult<SecurityStatusSnapshot> security,
        WindowsUpdateScanResult? windows)
    {
        int? pendingSecurityUpdates =
            windows?.State == WindowsUpdateQueryState.Succeeded
                ? windows.PendingUpdates.Count(IsSecurityUpdate)
                : null;
        SecurityStatusSnapshot snapshot =
            (security.Value ?? CreateUnavailableSecuritySnapshot(security.Error)) with
            {
                PendingSecurityUpdateCount = pendingSecurityUpdates
            };
        PublishProgress(new UpdateOverviewProgress(
            UpdateOverviewSection.Security,
            HasSecurityFailure(snapshot)
                ? UpdateOverviewSectionState.Failed
                : UpdateOverviewSectionState.Completed,
            DateTimeOffset.Now,
            SecurityStatus: snapshot));
    }

    private void PublishCheckingStates()
    {
        foreach (UpdateOverviewSection section in Enum.GetValues<UpdateOverviewSection>())
        {
            PublishProgress(new UpdateOverviewProgress(
                section,
                UpdateOverviewSectionState.Checking,
                DateTimeOffset.Now));
        }
    }

    private static bool HasSecurityFailure(SecurityStatusSnapshot snapshot) =>
        !string.IsNullOrWhiteSpace(snapshot.AntivirusError) ||
        !string.IsNullOrWhiteSpace(snapshot.FirewallError) ||
        !string.IsNullOrWhiteSpace(snapshot.DefenderError);

    private void PublishProgress(UpdateOverviewProgress progress)
    {
        EventHandler<UpdateOverviewProgress>? handlers;
        lock (_sync)
        {
            _currentProgress[progress.Section] = progress;
            handlers = ProgressAvailable;
        }

        if (handlers is null)
        {
            return;
        }

        foreach (EventHandler<UpdateOverviewProgress> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(this, progress);
            }
            catch (Exception exception)
            {
                Trace.TraceWarning($"Güncelleme ilerleme dinleyicisi başarısız oldu: {exception}");
            }
        }
    }

    private static bool IsSecurityUpdate(WindowsUpdateItem update)
    {
        string searchable = string.Join(
            " ",
            update.Title,
            update.Category,
            update.Severity);
        return searchable.Contains("security", StringComparison.OrdinalIgnoreCase) ||
               searchable.Contains("güvenlik", StringComparison.OrdinalIgnoreCase) ||
               searchable.Contains("critical", StringComparison.OrdinalIgnoreCase) ||
               searchable.Contains("kritik", StringComparison.OrdinalIgnoreCase) ||
               searchable.Contains("defender", StringComparison.OrdinalIgnoreCase) ||
               searchable.Contains("definition", StringComparison.OrdinalIgnoreCase);
    }

    private static SecurityStatusSnapshot CreateUnavailableSecuritySnapshot(
        string? error) =>
        new(
            [],
            null,
            SecurityProviderHealth.Unavailable,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            DateTimeOffset.Now,
            error,
            error,
            error);

    private static async Task<ComponentResult<T>> CaptureAsync<T>(
        Func<Task<T>> operation,
        string componentName,
        CancellationToken cancellationToken)
    {
        try
        {
            return new ComponentResult<T>(
                await operation().ConfigureAwait(false),
                null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            string error = $"{componentName} alınamadı: {exception.Message}";
            Trace.TraceWarning(error);
            return new ComponentResult<T>(default, error);
        }
    }

    private static async Task ObserveBackgroundRefreshAsync(
        Task<UpdateOverview> operation)
    {
        try
        {
            await operation.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Uygulama kapanışında beklenen iptal yolu.
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Arka plan güncelleme taraması başarısız oldu: {exception}");
        }
    }

    private sealed record ComponentResult<T>(T? Value, string? Error);
}
