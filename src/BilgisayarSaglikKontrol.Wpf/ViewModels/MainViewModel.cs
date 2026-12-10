using System.Collections.ObjectModel;
using System.Windows.Input;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class MainViewModel : ViewModelBase, IAsyncDisposable
{
    private ViewModelBase _currentViewModel = null!;
    private NavigationItemViewModel? _selectedNavigationItem;

    public MainViewModel(
        IApplicationService applicationService,
        IDashboardService dashboardService,
        IDashboardHistoryService dashboardHistoryService,
        IDiagnosticEngine diagnosticEngine,
        ISystemHealthService systemHealthService,
        ISystemInformationService systemInformationService,
        IWallpaperService wallpaperService,
        IDiskMetricsService diskMetricsService,
        IDiskUsageAnalysisService diskUsageAnalysisService,
        IMemoryMetricsService memoryMetricsService,
        INetworkService networkService,
        ICorporateNetworkDiagnosticService corporateNetworkDiagnosticService,
        global::BilgisayarSaglikKontrol.SpeedTestService speedTestService,
        ITemperatureSessionManager temperatureSessionManager,
        ITemperatureUserInteractionService temperatureInteractionService,
        IProcessHeatImpactService processHeatImpactService,
        IUpdateOverviewService updateOverviewService,
        IWindowsUpdateService windowsUpdateService,
        IUpdateLauncherService updateLauncherService,
        IReportDataCollector reportDataCollector,
        IPdfReportService pdfReportService,
        IReportUserInteractionService reportInteractionService,
        IUserPreferencesService preferencesService,
        Action<string> applyCulture)
    {
        ArgumentNullException.ThrowIfNull(applicationService);
        ArgumentNullException.ThrowIfNull(dashboardService);
        ArgumentNullException.ThrowIfNull(dashboardHistoryService);
        ArgumentNullException.ThrowIfNull(diagnosticEngine);
        ArgumentNullException.ThrowIfNull(systemHealthService);
        ArgumentNullException.ThrowIfNull(systemInformationService);
        ArgumentNullException.ThrowIfNull(wallpaperService);
        ArgumentNullException.ThrowIfNull(diskMetricsService);
        ArgumentNullException.ThrowIfNull(diskUsageAnalysisService);
        ArgumentNullException.ThrowIfNull(memoryMetricsService);
        ArgumentNullException.ThrowIfNull(networkService);
        ArgumentNullException.ThrowIfNull(corporateNetworkDiagnosticService);
        ArgumentNullException.ThrowIfNull(speedTestService);
        ArgumentNullException.ThrowIfNull(temperatureSessionManager);
        ArgumentNullException.ThrowIfNull(temperatureInteractionService);
        ArgumentNullException.ThrowIfNull(updateOverviewService);
        ArgumentNullException.ThrowIfNull(windowsUpdateService);
        ArgumentNullException.ThrowIfNull(updateLauncherService);
        ArgumentNullException.ThrowIfNull(reportDataCollector);
        ArgumentNullException.ThrowIfNull(pdfReportService);
        ArgumentNullException.ThrowIfNull(reportInteractionService);
        ArgumentNullException.ThrowIfNull(preferencesService);
        ArgumentNullException.ThrowIfNull(applyCulture);

        NavigationItems =
        [
            new(
                "Genel Bakış",
                "\uE80F",
                new DashboardViewModel(
                    dashboardService,
                    dashboardHistoryService,
                    diagnosticEngine,
                    systemHealthService),
                NavigationDestination.Dashboard),
            new(
                "Bilgisayar Bilgileri",
                "\uE7F8",
                new SystemInfoViewModel(
                    systemInformationService,
                    updateOverviewService,
                    systemHealthService,
                    wallpaperService),
                NavigationDestination.SystemInformation),
            new("Disk Durumu", "\uEDA2", new DiskViewModel(
                diskMetricsService,
                diskUsageAnalysisService,
                () => NavigateTo(NavigationItems![0])), NavigationDestination.Disk),
            new("RAM Kullanımı", "\uE964", new MemoryViewModel(memoryMetricsService, systemInformationService), NavigationDestination.Memory),
            new("İnternet Bağlantısı", "\uE774", new NetworkViewModel(networkService, corporateNetworkDiagnosticService), NavigationDestination.Network),
            new("İnternet Hız Testi", "\uE9D9", new SpeedTestViewModel(speedTestService), NavigationDestination.SpeedTest),
            new(
                "CPU ve GPU Sıcaklık",
                "\uE7A3",
                new TemperatureViewModel(
                    temperatureSessionManager,
                    temperatureInteractionService,
                    processHeatImpactService),
                NavigationDestination.Temperature),
            new(
                "Güncelleme Kontrolü",
                "\uE895",
                new UpdateViewModel(
                    updateOverviewService,
                    windowsUpdateService,
                    updateLauncherService),
                NavigationDestination.Updates),
            new(
                "PDF Raporu Oluştur",
                "\uE8A5",
                new ReportViewModel(
                    reportDataCollector,
                    pdfReportService,
                    reportInteractionService),
                NavigationDestination.Report),
            new("Ayarlar", "\uE713", new SettingsViewModel(preferencesService, applyCulture), NavigationDestination.Settings)
        ];

        NavigateCommand = new RelayCommand(
            Navigate,
            parameter => parameter is NavigationItemViewModel ||
                parameter is DiagnosticActionTarget target &&
                GetDiagnosticActionDestination(target).HasValue);
        ExitCommand = new RelayCommand(_ => applicationService.Shutdown());

        NavigateTo(NavigationItems[0]);
    }

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; }

    public ICommand NavigateCommand { get; }

    public ICommand ExitCommand { get; }

    public NavigationItemViewModel UpdateNavigationItem => NavigationItems[7];

    public ViewModelBase CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public async ValueTask DisposeAsync()
    {
        if (_selectedNavigationItem?.ViewModel is IActivatableViewModel activeViewModel)
        {
            activeViewModel.Deactivate();
        }

        foreach (IAsyncDisposable disposableViewModel in NavigationItems
                     .Select(item => item.ViewModel)
                     .OfType<IAsyncDisposable>())
        {
            await disposableViewModel.DisposeAsync().ConfigureAwait(false);
        }
    }

    public void ApplyLanguage(string languageCode)
    {
        string[] titles = languageCode.Equals("en-US", StringComparison.OrdinalIgnoreCase)
            ? ["Overview", "System Information", "Storage Status", "Memory Usage", "Network & Internet", "Internet Speed Test", "CPU & GPU Temperatures", "Windows Update", "Create PDF Report", "Settings"]
            : ["Genel Bakış", "Bilgisayar Bilgileri", "Disk Durumu", "RAM Kullanımı", "İnternet Bağlantısı", "İnternet Hız Testi", "CPU ve GPU Sıcaklık", "Güncelleme Kontrolü", "PDF Raporu Oluştur", "Ayarlar"];

        for (int index = 0; index < NavigationItems.Count; index++)
        {
            NavigationItems[index].Title = titles[index];
        }
    }

    public static NavigationDestination? GetDiagnosticActionDestination(
        DiagnosticActionTarget target) => target switch
    {
        DiagnosticActionTarget.Disk => NavigationDestination.Disk,
        DiagnosticActionTarget.Network => NavigationDestination.Network,
        DiagnosticActionTarget.Updates => NavigationDestination.Updates,
        DiagnosticActionTarget.Temperature => NavigationDestination.Temperature,
        DiagnosticActionTarget.Security => NavigationDestination.Updates,
        DiagnosticActionTarget.SystemInformation => NavigationDestination.SystemInformation,
        DiagnosticActionTarget.Memory => NavigationDestination.Memory,
        _ => null
    };

    private void Navigate(object? parameter)
    {
        switch (parameter)
        {
            case NavigationItemViewModel destination:
                NavigateTo(destination);
                break;
            case DiagnosticActionTarget target:
                NavigateDiagnosticAction(target);
                break;
        }
    }

    private void NavigateDiagnosticAction(DiagnosticActionTarget target)
    {
        NavigationDestination? destination = GetDiagnosticActionDestination(target);
        if (!destination.HasValue)
        {
            return;
        }

        NavigationItemViewModel item = NavigationItems.Single(
            navigationItem => navigationItem.Destination == destination.Value);
        NavigateTo(item);
    }

    private void NavigateTo(NavigationItemViewModel destination)
    {
        if (ReferenceEquals(_selectedNavigationItem, destination))
        {
            return;
        }

        if (_selectedNavigationItem is not null)
        {
            if (_selectedNavigationItem.ViewModel is IActivatableViewModel currentViewModel)
            {
                currentViewModel.Deactivate();
            }

            _selectedNavigationItem.IsSelected = false;
        }

        _selectedNavigationItem = destination;
        _selectedNavigationItem.IsSelected = true;
        CurrentViewModel = destination.ViewModel;

        if (CurrentViewModel is IActivatableViewModel nextViewModel)
        {
            nextViewModel.Activate();
        }
    }
}
