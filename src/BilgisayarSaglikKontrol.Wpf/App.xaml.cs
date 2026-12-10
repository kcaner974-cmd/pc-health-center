using System.Globalization;
using System.Windows;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Services;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Wpf;

public partial class App : Application
{
    private MainViewModel? _mainViewModel;
    private IDisposable? _cpuPerformanceServiceOwner;
    private IDisposable? _updateOverviewServiceOwner;
    private IDisposable? _wallpaperServiceOwner;

    protected override void OnStartup(StartupEventArgs e)
    {
        IUserPreferencesService preferencesService = new UserPreferencesService();
        ApplyCulture(preferencesService.LanguageCode);
        base.OnStartup(e);

        if (TryReadTemperatureHostPipeName(e.Args, out string pipeName))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = RunTemperatureSensorHostAsync(pipeName);
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;

        IApplicationService applicationService = new ApplicationService();
        var cpuPerformanceService = new CpuPerformanceService();
        _cpuPerformanceServiceOwner = cpuPerformanceService;
        IMemoryMetricsService memoryMetricsService = new MemoryMetricsService();
        IDiskMetricsService diskMetricsService = new DiskMetricsService();
        IDiskUsageAnalysisService diskUsageAnalysisService = new DiskUsageAnalysisService();
        IDiskPerformanceService diskPerformanceService = new DiskPerformanceService();
        IDashboardHistoryService dashboardHistoryService = new DashboardHistoryService();
        IDiagnosticEngine diagnosticEngine = new DiagnosticEngine(
            DiagnosticRuleCatalog.CreateDefault());
        ISystemHealthService systemHealthService = new SystemHealthService();
        ISystemInformationService systemInformationService = new SystemInformationService(
            memoryMetricsService,
            diskMetricsService);
        var wallpaperService = new WindowsWallpaperService();
        _wallpaperServiceOwner = wallpaperService;
        INetworkService networkService = new NetworkService();
        ICorporateNetworkDiagnosticService corporateNetworkDiagnosticService = new CorporateNetworkDiagnosticService();
        var speedTestService = new global::BilgisayarSaglikKontrol.SpeedTestService();
        IWindowsUpdateService windowsUpdateService = new WindowsUpdateService();
        IDisplayDriverService displayDriverService = new DisplayDriverService();
        ISecurityStatusService securityStatusService = new SecurityStatusService();
        IApplicationVersionService applicationVersionService =
            new ApplicationVersionService();
        var updateOverviewService = new UpdateOverviewService(
            windowsUpdateService,
            systemInformationService,
            displayDriverService,
            securityStatusService,
            applicationVersionService);
        _updateOverviewServiceOwner = updateOverviewService;
        IUpdateLauncherService updateLauncherService = new UpdateLauncherService();
        ITemperatureSessionManager temperatureSessionManager =
            new TemperatureSessionManager(cpuPerformanceService);
        ITemperatureUserInteractionService temperatureInteractionService =
            new TemperatureUserInteractionService();
        IProcessHeatImpactService processHeatImpactService = new ProcessHeatImpactService();
        IDashboardService dashboardService = new DashboardService(
            cpuPerformanceService,
            memoryMetricsService,
            diskMetricsService,
            diskPerformanceService,
            systemInformationService,
            networkService,
            speedTestService,
            temperatureSessionManager,
            updateOverviewService);
        IReportDataCollector reportDataCollector = new ReportDataCollector(
            systemInformationService,
            cpuPerformanceService,
            memoryMetricsService,
            diskMetricsService,
            networkService,
            speedTestService,
            temperatureSessionManager,
            updateOverviewService,
            securityStatusService,
            displayDriverService,
            applicationVersionService,
            systemHealthService);
        IPdfReportService pdfReportService = new PdfReportService();
        IReportUserInteractionService reportInteractionService =
            new ReportUserInteractionService();
        _mainViewModel = new MainViewModel(
            applicationService,
            dashboardService,
            dashboardHistoryService,
            diagnosticEngine,
            systemHealthService,
            systemInformationService,
            wallpaperService,
            diskMetricsService,
            diskUsageAnalysisService,
            memoryMetricsService,
            networkService,
            corporateNetworkDiagnosticService,
            speedTestService,
            temperatureSessionManager,
            temperatureInteractionService,
            processHeatImpactService,
            updateOverviewService,
            windowsUpdateService,
            updateLauncherService,
            reportDataCollector,
            pdfReportService,
            reportInteractionService,
            preferencesService,
            ApplyCulture);
        _mainViewModel.ApplyLanguage(preferencesService.LanguageCode);

        var window = new MainWindow
        {
            DataContext = _mainViewModel
        };

        MainWindow = window;
        window.Show();
        window.Dispatcher.BeginInvoke(
            LocalizedText.Apply,
            System.Windows.Threading.DispatcherPriority.Loaded,
            window);
    }

    private void ApplyCulture(string languageCode)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(
            languageCode.Equals("en-US", StringComparison.OrdinalIgnoreCase) ? "en-US" : "tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        LocalizedText.SetLanguage(culture.Name);

        if (MainWindow is FrameworkElement window)
        {
            window.Language = System.Windows.Markup.XmlLanguage.GetLanguage(culture.IetfLanguageTag);
            _mainViewModel?.ApplyLanguage(culture.Name);
            window.Dispatcher.BeginInvoke(
                LocalizedText.Apply,
                System.Windows.Threading.DispatcherPriority.Loaded,
                window);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_mainViewModel is not null)
        {
            _mainViewModel.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _mainViewModel = null;
        }

        _cpuPerformanceServiceOwner?.Dispose();
        _cpuPerformanceServiceOwner = null;
        _updateOverviewServiceOwner?.Dispose();
        _updateOverviewServiceOwner = null;
        _wallpaperServiceOwner?.Dispose();
        _wallpaperServiceOwner = null;

        base.OnExit(e);
    }

    private async Task RunTemperatureSensorHostAsync(string pipeName)
    {
        int exitCode = 0;
        try
        {
            await ElevatedTemperatureSensorHost.RunAsync(pipeName)
                .ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                $"Yönetici izinli sıcaklık sensörü kapandı: {exception}");
            exitCode = 1;
        }
        finally
        {
            Shutdown(exitCode);
        }
    }

    private static bool TryReadTemperatureHostPipeName(
        IReadOnlyList<string> args,
        out string pipeName)
    {
        pipeName = string.Empty;
        if (!args.Contains(
                "--temperature-sensor-host",
                StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        for (int index = 0; index < args.Count - 1; index++)
        {
            if (args[index].Equals(
                    "--pipe-name",
                    StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(args[index + 1]))
            {
                pipeName = args[index + 1];
                return true;
            }
        }

        return false;
    }
}
