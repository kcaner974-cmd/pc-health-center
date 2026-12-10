using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class UpdateViewModel : AsyncActivatableViewModel
{
    private readonly IUpdateOverviewService _overviewService;
    private readonly IWindowsUpdateService _windowsUpdateService;
    private readonly IUpdateLauncherService _launcherService;
    private readonly SynchronizationContext _uiContext;
    private readonly RelayCommand _checkNowCommand;
    private readonly RelayCommand _installAvailableUpdatesCommand;
    private CancellationTokenSource? _pageCancellation;
    private Task _manualRefreshTask = Task.CompletedTask;
    private Task _installationTask = Task.CompletedTask;
    private string? _windowsUpdateStatus;
    private string? _driverInformationStatus;
    private string? _securityStatus;
    private string? _applicationVersion;
    private string? _overallStatus;
    private string? _statusMessage;
    private string? _statusMessageSource;
    private string? _errorMessage;
    private string? _lastCheckText;
    private string _windowsUpdatesSubtitle = "Windows Update Agent tarafından uygulanabilir bulunan öğeler";
    private string _updateHistorySubtitle = "Windows Update Agent son 10 işlem kaydı";
    private string _systemInformationSubtitle = "Yalnızca bu bilgisayarda yüklü sürüm bilgisi";
    private string _driversSubtitle = "Win32_VideoController tarafından bildirilen yüklü sürücüler";
    private string _securitySubtitle = "Security Center, Defender ve Windows Firewall tarafından bildirilen durum";
    private string _pendingEmptyMessage = "Güncelleme sorgusu henüz çalıştırılmadı.";
    private string _historyEmptyMessage = "Güncelleme geçmişi henüz alınmadı.";
    private string? _windowsUpdateError;
    private string? _historyError;
    private string? _systemInformationError;
    private string? _displayDriverError;
    private string? _securityError;
    private UpdateOverviewSectionState _windowsUpdatesState = UpdateOverviewSectionState.Pending;
    private UpdateOverviewSectionState _systemInformationState = UpdateOverviewSectionState.Pending;
    private UpdateOverviewSectionState _driversState = UpdateOverviewSectionState.Pending;
    private UpdateOverviewSectionState _securityState = UpdateOverviewSectionState.Pending;
    private int _completedCheckCount;
    private string _checkProgressText = "0 / 4 kontrol tamamlandı";
    private bool _isBusy;
    private bool _isInstalling;
    private volatile bool _progressSubscriptionActive;
    private bool _showNvidiaActions;
    private bool _showAsusActions;
    private Brush _overallAccentBrush;
    private Brush _securityAccentBrush;
    private string _overallIconGlyph = "\uE946";
    private WindowsUpdateScanResult? _currentWindowsUpdate;
    private SystemInformationSnapshot? _currentSystemInformation;
    private IReadOnlyList<DriverInformation> _currentDisplayDrivers = [];
    private SecurityStatusSnapshot? _currentSecurityStatus;
    private ApplicationVersionInfo? _currentApplicationVersion;
    private DateTimeOffset? _lastCheckTimestamp;
    private bool _hasSystemInformationState;
    private bool _hasDisplayDriverState;
    private bool _hasSecurityState;

    public UpdateViewModel(
        IUpdateOverviewService overviewService,
        IWindowsUpdateService windowsUpdateService,
        IUpdateLauncherService launcherService)
    {
        _overviewService = overviewService
            ?? throw new ArgumentNullException(nameof(overviewService));
        _windowsUpdateService = windowsUpdateService
            ?? throw new ArgumentNullException(nameof(windowsUpdateService));
        _launcherService = launcherService
            ?? throw new ArgumentNullException(nameof(launcherService));
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _overallAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _securityAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _checkNowCommand = new RelayCommand(
            _ => StartManualRefresh(),
            _ => !IsBusy && !IsInstalling);
        _installAvailableUpdatesCommand = new RelayCommand(
            _ => StartInstallation(),
            _ => !IsBusy && !IsInstalling && PendingUpdates.Any(item =>
                item.Identity is not null && item.IsSelected));
        OpenWindowsUpdateCommand = new RelayCommand(
            _ => TryLaunch(
                _launcherService.OpenWindowsUpdateSettings,
                "Windows Update ayarları açılamadı."));
        OpenNvidiaCommand = new RelayCommand(
            _ => TryLaunch(
                _launcherService.OpenNvidiaDriverToolOrWebsite,
                "NVIDIA uygulaması veya sürücü sayfası açılamadı."));
        OpenMyAsusCommand = new RelayCommand(
            _ => TryLaunch(
                _launcherService.OpenMyAsus,
                "MyASUS uygulaması açılamadı."));
        OpenAsusSupportCommand = new RelayCommand(
            _ => TryLaunch(
                _launcherService.OpenAsusSupport,
                "ASUS destek sayfası açılamadı."));
        LocalizedText.LanguageChanged += OnLanguageChanged;
        RefreshSectionSubtitles();

        if (_overviewService.Current is { } current)
        {
            ApplyOverview(current);
        }
    }

    public string? WindowsUpdateStatus { get => _windowsUpdateStatus; private set => SetProperty(ref _windowsUpdateStatus, value); }
    public string? DriverInformationStatus { get => _driverInformationStatus; private set => SetProperty(ref _driverInformationStatus, value); }
    public string? SecurityStatus { get => _securityStatus; private set => SetProperty(ref _securityStatus, value); }
    public string? ApplicationVersion { get => _applicationVersion; private set => SetProperty(ref _applicationVersion, value); }
    public string? OverallStatus { get => _overallStatus; private set => SetProperty(ref _overallStatus, value); }
    public string? StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
    public string? LastCheckText { get => _lastCheckText; private set => SetProperty(ref _lastCheckText, value); }
    public string WindowsUpdatesSubtitle { get => _windowsUpdatesSubtitle; private set => SetProperty(ref _windowsUpdatesSubtitle, value); }
    public string UpdateHistorySubtitle { get => _updateHistorySubtitle; private set => SetProperty(ref _updateHistorySubtitle, value); }
    public string SystemInformationSubtitle { get => _systemInformationSubtitle; private set => SetProperty(ref _systemInformationSubtitle, value); }
    public string DriversSubtitle { get => _driversSubtitle; private set => SetProperty(ref _driversSubtitle, value); }
    public string SecuritySubtitle { get => _securitySubtitle; private set => SetProperty(ref _securitySubtitle, value); }
    public UpdateOverviewSectionState WindowsUpdatesState
    {
        get => _windowsUpdatesState;
        private set
        {
            if (SetSectionState(ref _windowsUpdatesState, value))
            {
                RaisePropertyChanged(nameof(IsWindowsUpdateLoading));
            }
        }
    }
    public UpdateOverviewSectionState SystemInformationState { get => _systemInformationState; private set => SetSectionState(ref _systemInformationState, value); }
    public UpdateOverviewSectionState DriversState { get => _driversState; private set => SetSectionState(ref _driversState, value); }
    public UpdateOverviewSectionState SecurityState { get => _securityState; private set => SetSectionState(ref _securityState, value); }
    public int CompletedCheckCount { get => _completedCheckCount; private set => SetProperty(ref _completedCheckCount, value); }
    public int TotalCheckCount => Enum.GetValues<UpdateOverviewSection>().Length;
    public string CheckProgressText { get => _checkProgressText; private set => SetProperty(ref _checkProgressText, value); }
    public string PendingEmptyMessage { get => _pendingEmptyMessage; private set => SetProperty(ref _pendingEmptyMessage, value); }
    public string HistoryEmptyMessage { get => _historyEmptyMessage; private set => SetProperty(ref _historyEmptyMessage, value); }
    public bool IsWindowsUpdateLoading =>
        WindowsUpdatesState == UpdateOverviewSectionState.Checking;
    public bool IsWorking => IsBusy || IsInstalling;

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                _checkNowCommand.RaiseCanExecuteChanged();
                _installAvailableUpdatesCommand.RaiseCanExecuteChanged();
                RaisePropertyChanged(nameof(IsWorking));
            }
        }
    }

    public bool IsInstalling
    {
        get => _isInstalling;
        private set
        {
            if (SetProperty(ref _isInstalling, value))
            {
                _checkNowCommand.RaiseCanExecuteChanged();
                _installAvailableUpdatesCommand.RaiseCanExecuteChanged();
                RaisePropertyChanged(nameof(IsWorking));
            }
        }
    }

    public bool ShowNvidiaActions { get => _showNvidiaActions; private set => SetProperty(ref _showNvidiaActions, value); }
    public bool ShowAsusActions { get => _showAsusActions; private set => SetProperty(ref _showAsusActions, value); }
    public Brush OverallAccentBrush { get => _overallAccentBrush; private set => SetProperty(ref _overallAccentBrush, value); }
    public Brush SecurityAccentBrush { get => _securityAccentBrush; private set => SetProperty(ref _securityAccentBrush, value); }
    public string OverallIconGlyph { get => _overallIconGlyph; private set => SetProperty(ref _overallIconGlyph, value); }

    public ICommand CheckNowCommand => _checkNowCommand;
    public ICommand InstallAvailableUpdatesCommand => _installAvailableUpdatesCommand;
    public ICommand OpenWindowsUpdateCommand { get; }
    public ICommand OpenNvidiaCommand { get; }
    public ICommand OpenMyAsusCommand { get; }
    public ICommand OpenAsusSupportCommand { get; }

    public ObservableCollection<UpdateItemViewModel> PendingUpdates { get; } = [];
    public ObservableCollection<UpdateHistoryItemViewModel> UpdateHistory { get; } = [];
    public ObservableCollection<DisplayDriverViewModel> DisplayDrivers { get; } = [];
    public ObservableCollection<DetailItemViewModel> BiosDetails { get; } = [];
    public ObservableCollection<DetailItemViewModel> SecurityDetails { get; } = [];

    protected override void OnActivating()
    {
        _pageCancellation?.Dispose();
        _pageCancellation = new CancellationTokenSource();
        _progressSubscriptionActive = true;
        _overviewService.ProgressAvailable += OnOverviewProgressAvailable;

        bool refreshRequired = !_overviewService.IsCurrentCacheFresh;

        if (_overviewService.Current is { } current)
        {
            ApplyOverview(current);
        }

        if (refreshRequired)
        {
            SetCheckingSubtitles();
            SetAllSectionStates(UpdateOverviewSectionState.Checking);
            SetStatusMessage(_overviewService.Current is null
                ? "Güncellemeler denetleniyor..."
                : "Son bilinen sonuçlar gösteriliyor; güncellemeler denetleniyor...");
        }

        foreach (UpdateOverviewProgress progress in _overviewService.CurrentProgress)
        {
            ApplyProgress(progress);
        }
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _pageCancellation?.Token ?? CancellationToken.None);
        await LoadCachedOrRefreshAsync(linked.Token).ConfigureAwait(false);
    }

    protected override void OnDeactivating()
    {
        _progressSubscriptionActive = false;
        _overviewService.ProgressAvailable -= OnOverviewProgressAvailable;
        _pageCancellation?.Cancel();
    }

    protected override async ValueTask OnDisposedAsync()
    {
        _progressSubscriptionActive = false;
        _overviewService.ProgressAvailable -= OnOverviewProgressAvailable;
        LocalizedText.LanguageChanged -= OnLanguageChanged;
        _pageCancellation?.Cancel();
        try
        {
            await _manualRefreshTask.ConfigureAwait(false);
            await _installationTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Sayfa kapanışındaki beklenen iptal yolu.
        }
        _pageCancellation?.Dispose();
        _pageCancellation = null;
    }

    protected override void OnActivationFailed(Exception exception)
    {
        Trace.TraceError($"Güncelleme ekranı hazırlanamadı: {exception}");
        PostToUi(() =>
        {
            IsBusy = false;
            SetStatusMessage("Güncelleme ve güvenlik bilgileri yüklenemedi.");
            ErrorMessage = Localize("Ayrıntılar tanılama günlüğüne kaydedildi.");
        });
    }

    private void StartManualRefresh()
    {
        if (!_manualRefreshTask.IsCompleted)
        {
            return;
        }

        CancellationToken token = _pageCancellation?.Token ??
                                  CancellationToken.None;
        _manualRefreshTask = RefreshAndApplyAsync(token);
    }

    private async Task RefreshAndApplyAsync(CancellationToken cancellationToken)
    {
        PostToUi(() =>
        {
            IsBusy = true;
            SetCheckingSubtitles();
            SetAllSectionStates(UpdateOverviewSectionState.Checking);
            SetStatusMessage("Son bilinen sonuçlar gösteriliyor; güncellemeler denetleniyor...");
        });

        try
        {
            UpdateOverview overview = await _overviewService
                .RefreshAsync(cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            PostToUi(() => ApplyOverview(overview));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            PostToUi(() => SetStatusMessage("Güncelleme kontrolü iptal edildi."));
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Manuel güncelleme kontrolü başarısız oldu: {exception}");
            PostToUi(() =>
            {
                SetStatusMessage("Güncelleme kontrolü tamamlanamadı.");
                ErrorMessage = Localize("Ayrıntılar tanılama günlüğüne kaydedildi.");
            });
        }
        finally
        {
            PostToUi(() => IsBusy = false);
        }
    }

    private async Task LoadCachedOrRefreshAsync(CancellationToken cancellationToken)
    {
        bool refreshRequired = !_overviewService.IsCurrentCacheFresh;
        PostToUi(() =>
        {
            IsBusy = refreshRequired;
            if (refreshRequired)
            {
                SetCheckingSubtitles();
                SetAllSectionStates(UpdateOverviewSectionState.Checking);
                SetStatusMessage(_overviewService.Current is null
                    ? "Güncellemeler denetleniyor..."
                    : "Son bilinen sonuçlar gösteriliyor; güncellemeler denetleniyor...");
            }
        });

        try
        {
            UpdateOverview overview = await _overviewService
                .GetCurrentOrRefreshAsync(cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            PostToUi(() => ApplyOverview(overview));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            PostToUi(() => SetStatusMessage("Güncelleme kontrolü iptal edildi."));
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Arka plan güncelleme kontrolü başarısız oldu: {exception}");
            PostToUi(() =>
            {
                SetStatusMessage("Güncelleme kontrolü tamamlanamadı.");
                ErrorMessage = Localize("Ayrıntılar tanılama günlüğüne kaydedildi.");
            });
        }
        finally
        {
            PostToUi(() => IsBusy = false);
        }
    }

    private void OnOverviewProgressAvailable(
        object? sender,
        UpdateOverviewProgress progress)
    {
        if (!_progressSubscriptionActive)
        {
            return;
        }

        PostToUi(() =>
        {
            if (_progressSubscriptionActive && !IsDisposed)
            {
                ApplyProgress(progress);
            }
        });
    }

    private void ApplyOverview(UpdateOverview overview)
    {
        _currentApplicationVersion = overview.ApplicationVersion;
        _lastCheckTimestamp = overview.Timestamp;
        ApplyWindowsUpdates(overview.WindowsUpdate);
        ApplySystemInformation(
            overview.SystemInformation,
            overview.SystemInformationError);
        ApplyDrivers(overview.DisplayAdapters, overview.DisplayDriverError);
        ApplySecurity(overview.SecurityStatus);
        WindowsUpdatesState = overview.WindowsUpdate.State == WindowsUpdateQueryState.Failed
            ? UpdateOverviewSectionState.Failed
            : UpdateOverviewSectionState.Completed;
        SystemInformationState = overview.SystemInformationError is null
            ? UpdateOverviewSectionState.Completed
            : UpdateOverviewSectionState.Failed;
        DriversState = overview.DisplayDriverError is null
            ? UpdateOverviewSectionState.Completed
            : UpdateOverviewSectionState.Failed;
        SecurityState = HasSecurityError(overview.SecurityStatus)
            ? UpdateOverviewSectionState.Failed
            : UpdateOverviewSectionState.Completed;
        RefreshApplicationVersion();
        RefreshLastCheckText();
        SetStatusMessage(overview.WindowsUpdateStatus == WindowsUpdateQueryState.Failed
            ? "Donanım ve güvenlik bilgileri alındı; Windows Update kontrol edilemedi."
            : "Güncelleme ve güvenlik kontrolü tamamlandı.");
        UpdateErrorMessage();
    }

    private void ApplyProgress(UpdateOverviewProgress progress)
    {
        SetSectionState(progress.Section, progress.State);
        if (progress.State is UpdateOverviewSectionState.Pending or
            UpdateOverviewSectionState.Checking)
        {
            return;
        }

        switch (progress.Section)
        {
            case UpdateOverviewSection.WindowsUpdates when progress.WindowsUpdate is not null:
                ApplyWindowsUpdates(progress.WindowsUpdate);
                _lastCheckTimestamp = progress.WindowsUpdate.CheckedAt;
                RefreshLastCheckText();
                SetStatusMessage(progress.WindowsUpdate.State == WindowsUpdateQueryState.Failed
                    ? "Windows Update kontrolü tamamlanamadı; diğer bölümler denetlenmeye devam ediyor."
                    : "Windows Update sonucu alındı; diğer bölümler denetlenmeye devam ediyor.");
                break;
            case UpdateOverviewSection.SystemInformation:
                ApplySystemInformation(
                    progress.SystemInformation,
                    progress.SystemInformationError);
                SetStatusMessage("BIOS ve sistem bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.");
                break;
            case UpdateOverviewSection.DisplayDrivers:
                ApplyDrivers(
                    progress.DisplayDrivers ?? [],
                    progress.DisplayDriverError);
                SetStatusMessage("Sürücü bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.");
                break;
            case UpdateOverviewSection.Security when progress.SecurityStatus is not null:
                ApplySecurity(progress.SecurityStatus);
                SetStatusMessage("Güvenlik bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.");
                break;
            default:
                return;
        }

        UpdateErrorMessage();
    }

    private void ApplyWindowsUpdates(WindowsUpdateScanResult windows)
    {
        _currentWindowsUpdate = windows;
        HashSet<WindowsUpdateIdentity> unselectedUpdates = PendingUpdates
            .Where(item => !item.IsSelected && item.Identity is not null)
            .Select(item => item.Identity!)
            .ToHashSet();
        int? pendingCount = windows.PendingUpdateCount;
        switch (windows.State)
        {
            case WindowsUpdateQueryState.Succeeded when pendingCount == 0:
                WindowsUpdateStatus = Localize("Bekleyen yok");
                OverallStatus = Localize("Bekleyen Windows güncellemesi bulunamadı");
                OverallAccentBrush = ResolveBrush("SuccessBrush", Brushes.LimeGreen);
                OverallIconGlyph = "\uE73E";
                PendingEmptyMessage = Localize("Bekleyen uygulanabilir Windows güncellemesi bulunamadı.");
                break;
            case WindowsUpdateQueryState.Succeeded:
                WindowsUpdateStatus = Localize($"{pendingCount} bekliyor");
                OverallStatus = Localize($"{pendingCount} Windows güncellemesi bekliyor");
                OverallAccentBrush = ResolveBrush("WarningBrush", Brushes.Orange);
                OverallIconGlyph = "\uE7BA";
                PendingEmptyMessage = Localize("Bekleyen güncelleme bulunamadı.");
                break;
            default:
                WindowsUpdateStatus = Localize("Kontrol edilemedi");
                OverallStatus = Localize("Güncelleme durumu kontrol edilemedi");
                OverallAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
                OverallIconGlyph = "\uE946";
                PendingEmptyMessage = Localize("Windows Update sorgusu tamamlanamadı.");
                break;
        }

        ReplaceItems(
            PendingUpdates,
            windows.PendingUpdates.Select(update =>
                new UpdateItemViewModel
                {
                    Identity = update.UpdateId is not null && update.RevisionNumber.HasValue
                        ? new WindowsUpdateIdentity(
                            update.UpdateId,
                            update.RevisionNumber.Value)
                        : null,
                    Title = update.Title,
                    KbArticle = JoinValues(update.KbArticleIds),
                    Category = LocalizeNullable(update.Category),
                    Size = FormatBytes(update.MaximumDownloadSizeBytes),
                    Status = LocalizeNullable(FormatDownloadState(update.IsDownloaded)),
                    Restart = LocalizeNullable(FormatRestart(update.MayRequireRestart)),
                    Severity = update.Severity
                }));
        foreach (UpdateItemViewModel update in PendingUpdates)
        {
            if (update.Identity is not null && unselectedUpdates.Contains(update.Identity))
            {
                update.IsSelected = false;
            }
            update.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(UpdateItemViewModel.IsSelected))
                {
                    _installAvailableUpdatesCommand.RaiseCanExecuteChanged();
                }
            };
        }
        _installAvailableUpdatesCommand.RaiseCanExecuteChanged();
        ReplaceItems(
            UpdateHistory,
            windows.History.Select(item =>
                new UpdateHistoryItemViewModel
                {
                    Date = FormatDateTime(item.Date),
                    Title = item.Title,
                    Operation = LocalizeNullable(item.Operation),
                    Result = LocalizeNullable(item.Result)
                }));
        HistoryEmptyMessage = windows.HistoryErrorMessage is null
            ? Localize("Windows Update geçmişinde kayıt bulunamadı.")
            : Localize("Güncelleme geçmişi alınamadı.");
        WindowsUpdatesSubtitle = Localize("Windows Update Agent tarafından uygulanabilir bulunan öğeler");
        UpdateHistorySubtitle = Localize("Windows Update Agent son 10 işlem kaydı");
        _windowsUpdateError = windows.ErrorMessage;
        _historyError = windows.HistoryErrorMessage;
    }

    private void ApplySystemInformation(
        SystemInformationSnapshot? system,
        string? error)
    {
        _hasSystemInformationState = true;
        _currentSystemInformation = system;
        ReplaceItems(
            BiosDetails,
            CreateBiosDetails(system));
        ShowAsusActions = Contains(system?.SystemManufacturer, "ASUS");
        SystemInformationSubtitle = Localize(error is null
            ? "Yalnızca bu bilgisayarda yüklü sürüm bilgisi"
            : "BIOS ve sistem bilgileri alınamadı.");
        _systemInformationError = error;
    }

    private void ApplyDrivers(
        IReadOnlyList<DriverInformation> drivers,
        string? error)
    {
        _hasDisplayDriverState = true;
        _currentDisplayDrivers = drivers;
        DriverInformationStatus = Localize(drivers.Count > 0
            ? $"{drivers.Count} bağdaştırıcı"
            : error is null
                ? "Bağdaştırıcı bulunamadı"
                : "Kontrol edilemedi");
        ReplaceItems(
            DisplayDrivers,
            drivers.Select(driver =>
                new DisplayDriverViewModel
                {
                    Name = driver.Name,
                    Manufacturer = driver.Manufacturer,
                    InstalledVersion = string.IsNullOrWhiteSpace(driver.DriverVersion)
                        ? null
                        : Localize($"Yüklü sürüm: {driver.DriverVersion}"),
                    DriverDate = FormatDate(driver.DriverDate),
                    DeviceStatus = driver.DeviceStatus
                }));
        ShowNvidiaActions = drivers.Any(driver =>
            Contains(driver.Name, "NVIDIA") ||
            Contains(driver.Manufacturer, "NVIDIA"));
        DriversSubtitle = Localize(error is null
            ? "Win32_VideoController tarafından bildirilen yüklü sürücüler"
            : "Ekran kartı sürücü bilgileri alınamadı.");
        _displayDriverError = error;
    }

    private void ApplySecurity(SecurityStatusSnapshot security)
    {
        _hasSecurityState = true;
        _currentSecurityStatus = security;
        SecurityEvaluation evaluation = SecurityStatusPolicy.Evaluate(security);
        SecurityStatus = Localize(evaluation.StatusText);
        SecurityAccentBrush = evaluation.Level switch
        {
            SecurityEvaluationLevel.Good =>
                ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            SecurityEvaluationLevel.Warning =>
                ResolveBrush("WarningBrush", Brushes.Orange),
            _ => ResolveBrush("NeutralStatusBrush", Brushes.SlateGray)
        };
        ApplySecurityDetails(security);
        SecuritySubtitle = Localize("Security Center, Defender ve Windows Firewall tarafından bildirilen durum");
        _securityError = JoinErrors(
            security.AntivirusError,
            security.FirewallError,
            security.DefenderError);
    }

    private static IEnumerable<DetailItemViewModel> CreateBiosDetails(
        SystemInformationSnapshot? system) =>
        new[]
        {
            new DetailItemViewModel { Label = Localize("Sistem Üreticisi"), Value = system?.SystemManufacturer },
            new DetailItemViewModel { Label = Localize("Sistem Modeli"), Value = system?.SystemModel },
            new DetailItemViewModel { Label = Localize("BIOS Üreticisi"), Value = system?.BiosManufacturer },
            new DetailItemViewModel { Label = Localize("Mevcut BIOS"), Value = system?.BiosVersion },
            new DetailItemViewModel
            {
                Label = Localize("BIOS Tarihi"),
                Value = FormatDate(system?.BiosReleaseDate)
            }
        };

    private void SetCheckingSubtitles()
    {
        WindowsUpdatesSubtitle = Localize("Güncellemeler denetleniyor...");
        UpdateHistorySubtitle = Localize("Güncelleme geçmişi denetleniyor...");
        SystemInformationSubtitle = Localize("BIOS ve sistem bilgileri denetleniyor...");
        DriversSubtitle = Localize("Ekran kartı ve sürücü bilgileri denetleniyor...");
        SecuritySubtitle = Localize("Güvenlik durumu denetleniyor...");
    }

    private void OnLanguageChanged(object? sender, EventArgs e) =>
        PostToUi(RefreshLocalizedState);

    private void RefreshLocalizedState()
    {
        if (_currentWindowsUpdate is not null)
        {
            ApplyWindowsUpdates(_currentWindowsUpdate);
        }
        if (_hasSystemInformationState)
        {
            ApplySystemInformation(_currentSystemInformation, _systemInformationError);
        }
        if (_hasDisplayDriverState)
        {
            ApplyDrivers(_currentDisplayDrivers, _displayDriverError);
        }
        if (_hasSecurityState && _currentSecurityStatus is not null)
        {
            ApplySecurity(_currentSecurityStatus);
        }

        RefreshApplicationVersion();
        RefreshLastCheckText();
        RefreshSectionSubtitles();
        UpdateCheckProgress();
        StatusMessage = LocalizeNullable(_statusMessageSource);
    }

    private void RefreshSectionSubtitles()
    {
        WindowsUpdatesSubtitle = Localize(WindowsUpdatesState == UpdateOverviewSectionState.Checking
            ? "Güncellemeler denetleniyor..."
            : "Windows Update Agent tarafından uygulanabilir bulunan öğeler");
        UpdateHistorySubtitle = Localize(WindowsUpdatesState == UpdateOverviewSectionState.Checking
            ? "Güncelleme geçmişi denetleniyor..."
            : "Windows Update Agent son 10 işlem kaydı");
        SystemInformationSubtitle = Localize(SystemInformationState == UpdateOverviewSectionState.Checking
            ? "BIOS ve sistem bilgileri denetleniyor..."
            : _systemInformationError is null
            ? "Yalnızca bu bilgisayarda yüklü sürüm bilgisi"
            : "BIOS ve sistem bilgileri alınamadı.");
        DriversSubtitle = Localize(DriversState == UpdateOverviewSectionState.Checking
            ? "Ekran kartı ve sürücü bilgileri denetleniyor..."
            : _displayDriverError is null
            ? "Win32_VideoController tarafından bildirilen yüklü sürücüler"
            : "Ekran kartı sürücü bilgileri alınamadı.");
        SecuritySubtitle = Localize(SecurityState == UpdateOverviewSectionState.Checking
            ? "Güvenlik durumu denetleniyor..."
            : "Security Center, Defender ve Windows Firewall tarafından bildirilen durum");
    }

    private static string Localize(string value) => LocalizedText.Translate(value);

    private static string? LocalizeNullable(string? value) =>
        value is null ? null : Localize(value);

    private void SetStatusMessage(string? source)
    {
        _statusMessageSource = source;
        StatusMessage = LocalizeNullable(source);
    }

    private void RefreshApplicationVersion() =>
        ApplicationVersion = string.IsNullOrWhiteSpace(_currentApplicationVersion?.DisplayVersion)
            ? null
            : Localize($"Sürüm {_currentApplicationVersion.DisplayVersion}");

    private void RefreshLastCheckText() =>
        LastCheckText = _lastCheckTimestamp.HasValue
            ? $"{Localize("Son kontrol: ")}{FormatDateTime(_lastCheckTimestamp)}"
            : null;

    private void SetAllSectionStates(UpdateOverviewSectionState state)
    {
        WindowsUpdatesState = state;
        SystemInformationState = state;
        DriversState = state;
        SecurityState = state;
    }

    private void SetSectionState(
        UpdateOverviewSection section,
        UpdateOverviewSectionState state)
    {
        switch (section)
        {
            case UpdateOverviewSection.WindowsUpdates:
                WindowsUpdatesState = state;
                break;
            case UpdateOverviewSection.SystemInformation:
                SystemInformationState = state;
                break;
            case UpdateOverviewSection.DisplayDrivers:
                DriversState = state;
                break;
            case UpdateOverviewSection.Security:
                SecurityState = state;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(section), section, null);
        }

        UpdateCheckProgress();
    }

    private bool SetSectionState(
        ref UpdateOverviewSectionState field,
        UpdateOverviewSectionState value)
    {
        bool changed = SetProperty(ref field, value);
        if (changed)
        {
            UpdateCheckProgress();
        }

        return changed;
    }

    private void UpdateCheckProgress()
    {
        CompletedCheckCount = CountCompletedSections();
        CheckProgressText = Localize($"{CompletedCheckCount} / {TotalCheckCount} kontrol tamamlandı");
    }

    private int CountCompletedSections() =>
        new[]
        {
            WindowsUpdatesState,
            SystemInformationState,
            DriversState,
            SecurityState
        }.Count(state => state is UpdateOverviewSectionState.Completed or
                          UpdateOverviewSectionState.Failed);

    private static bool HasSecurityError(SecurityStatusSnapshot security) =>
        !string.IsNullOrWhiteSpace(security.AntivirusError) ||
        !string.IsNullOrWhiteSpace(security.FirewallError) ||
        !string.IsNullOrWhiteSpace(security.DefenderError);

    private void UpdateErrorMessage() =>
        ErrorMessage = JoinErrors(
            _windowsUpdateError,
            _systemInformationError,
            _displayDriverError,
            _securityError,
            _historyError);

    private void ApplySecurityDetails(SecurityStatusSnapshot security)
    {
        string? antivirusProducts = JoinValues(
            security.AntivirusProducts.Select(product => product.Name));
        ReplaceItems(
            SecurityDetails,
            new[]
            {
                new DetailItemViewModel { Label = Localize("Kayıtlı Antivirüs"), Value = antivirusProducts },
                new DetailItemViewModel { Label = Localize("Antivirüs Sağlayıcı Durumu"), Value = LocalizeNullable(FormatProviderHealth(security.AntivirusHealth)) },
                new DetailItemViewModel { Label = Localize("Defender Gerçek Zamanlı Koruma"), Value = LocalizeNullable(FormatEnabled(security.DefenderRealtimeProtection)) },
                new DetailItemViewModel { Label = "Firewall / Domain", Value = LocalizeNullable(FormatEnabled(security.FirewallDomainEnabled)) },
                new DetailItemViewModel { Label = "Firewall / Private", Value = LocalizeNullable(FormatEnabled(security.FirewallPrivateEnabled)) },
                new DetailItemViewModel { Label = "Firewall / Public", Value = LocalizeNullable(FormatEnabled(security.FirewallPublicEnabled)) },
                new DetailItemViewModel
                {
                    Label = Localize("Bekleyen Güvenlik Güncellemesi"),
                    Value = security.PendingSecurityUpdateCount?.ToString(
                        CultureInfo.CurrentCulture)
                }
            });
    }

    private void TryLaunch(Func<bool> launch, string failureMessage)
    {
        if (!launch())
        {
            ErrorMessage = Localize(failureMessage);
        }
    }

    private void StartInstallation()
    {
        if (!_installationTask.IsCompleted)
        {
            return;
        }

        WindowsUpdateIdentity[] selectedUpdates = PendingUpdates
            .Where(item => item.IsSelected && item.Identity is not null)
            .Select(item => item.Identity!)
            .Distinct()
            .ToArray();
        if (selectedUpdates.Length == 0)
        {
            return;
        }

        string confirmationText = $"{Localize($"{selectedUpdates.Length} Windows güncellemesi indirilecek ve kurulacak.")} " +
            Localize("Bu işlem uzun sürebilir ve bilgisayarın yeniden başlatılmasını gerektirebilir. Devam etmek istiyor musunuz?");
        MessageBoxResult confirmation = MessageBox.Show(
            Application.Current?.MainWindow,
            confirmationText,
            Localize("Windows güncellemelerini kur"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        _installationTask = InstallAndRefreshAsync(selectedUpdates);
    }

    private async Task InstallAndRefreshAsync(
        IReadOnlyCollection<WindowsUpdateIdentity> selectedUpdates)
    {
        PostToUi(() =>
        {
            IsInstalling = true;
            ErrorMessage = null;
            SetStatusMessage("Windows güncellemeleri indiriliyor ve kuruluyor...");
        });

        try
        {
            WindowsUpdateInstallationResult result = await _windowsUpdateService
                .DownloadAndInstallAsync(selectedUpdates)
                .ConfigureAwait(false);
            PostToUi(() =>
            {
                if (!result.Succeeded)
                {
                    if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
                    {
                        Trace.TraceError(
                            $"Windows güncellemeleri kurulamadı: {result.ErrorMessage}");
                    }
                    ErrorMessage = Localize("Windows güncellemeleri kurulamadı. Ayrıntılar tanılama günlüğüne kaydedildi.");
                    return;
                }

                SetStatusMessage(result.RebootRequired
                    ? "Güncellemeler kuruldu. Değişikliklerin tamamlanması için yeniden başlatma gerekiyor."
                    : "Güncellemeler başarıyla kuruldu.");
            });

            if (result.Succeeded)
            {
                await RefreshAndApplyAsync(CancellationToken.None)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Windows güncelleme kurulumu başarısız oldu: {exception}");
            PostToUi(() => ErrorMessage = Localize(
                "Windows güncellemeleri kurulamadı. Ayrıntılar tanılama günlüğüne kaydedildi."));
        }
        finally
        {
            PostToUi(() => IsInstalling = false);
        }
    }

    private void PostToUi(Action action)
    {
        Dispatcher dispatcher = Application.Current?.Dispatcher ??
            Dispatcher.CurrentDispatcher;
        if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
        {
            return;
        }

        _uiContext.Post(static state => ((Action)state!).Invoke(), action);
    }

    private static string? FormatBytes(long? bytes)
    {
        if (!bytes.HasValue || bytes.Value < 0)
        {
            return null;
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes.Value;
        int unitIndex = 0;
        while (value >= 1024D && unitIndex < units.Length - 1)
        {
            value /= 1024D;
            unitIndex++;
        }

        return $"{value.ToString("0.#", CultureInfo.CurrentCulture)} {units[unitIndex]}";
    }

    internal static string? FormatDate(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);

    internal static string? FormatDateTime(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    private static string? FormatDownloadState(bool? value) => value switch
    {
        true => "İndirildi",
        false => "İndirilmedi",
        _ => null
    };

    private static string? FormatRestart(bool? value) => value switch
    {
        true => "Gerekebilir",
        false => "Beklenmiyor",
        _ => null
    };

    private static string? FormatEnabled(bool? value) => value switch
    {
        true => "Açık",
        false => "Kapalı",
        _ => null
    };

    private static string? FormatProviderHealth(SecurityProviderHealth health) =>
        health switch
        {
            SecurityProviderHealth.Good => "İyi",
            SecurityProviderHealth.NotMonitored => "Windows tarafından izlenmiyor",
            SecurityProviderHealth.Poor => "Sorun bildiriyor",
            SecurityProviderHealth.Snooze => "Geçici olarak ertelendi",
            SecurityProviderHealth.Unknown => "Bilinmiyor",
            _ => null
        };

    private static bool Contains(string? value, string expected) =>
        value?.Contains(expected, StringComparison.OrdinalIgnoreCase) == true;

    private static string? JoinValues(IEnumerable<string?> values)
    {
        string result = string.Join(
            ", ",
            values.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static string? JoinErrors(params string?[] values)
    {
        string result = string.Join(
            Environment.NewLine,
            values
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private static void ReplaceItems<T>(
        ObservableCollection<T> target,
        IEnumerable<T> source)
    {
        target.Clear();
        foreach (T item in source)
        {
            target.Add(item);
        }
    }
}
