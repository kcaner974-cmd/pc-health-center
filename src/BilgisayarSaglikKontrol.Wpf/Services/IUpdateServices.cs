using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IWindowsUpdateService
{
    Task<WindowsUpdateScanResult> ScanAsync(
        CancellationToken cancellationToken = default);

    Task<WindowsUpdateInstallationResult> DownloadAndInstallAsync(
        IReadOnlyCollection<WindowsUpdateIdentity> updates,
        CancellationToken cancellationToken = default);
}

public interface IDisplayDriverService
{
    Task<IReadOnlyList<DriverInformation>> GetInstalledDriversAsync(
        CancellationToken cancellationToken = default);
}

public interface ISecurityStatusService
{
    Task<SecurityStatusSnapshot> GetStatusAsync(
        CancellationToken cancellationToken = default);
}

public interface IApplicationVersionService
{
    ApplicationVersionInfo GetCurrentVersion();
}

public interface IUpdateOverviewService : IDisposable
{
    UpdateOverview? Current { get; }
    bool IsCurrentCacheFresh { get; }
    IReadOnlyList<UpdateOverviewProgress> CurrentProgress { get; }
    int CompletedSectionCount { get; }

    event EventHandler<UpdateOverviewProgress>? ProgressAvailable;

    void EnsureRefreshStarted();

    Task<UpdateOverview> GetCurrentOrRefreshAsync(
        CancellationToken cancellationToken = default);

    Task<UpdateOverview> RefreshAsync(
        CancellationToken cancellationToken = default);
}

public interface IUpdateLauncherService
{
    bool OpenWindowsUpdateSettings();
    bool OpenNvidiaDriverToolOrWebsite();
    bool OpenMyAsus();
    bool OpenAsusSupport();
}
