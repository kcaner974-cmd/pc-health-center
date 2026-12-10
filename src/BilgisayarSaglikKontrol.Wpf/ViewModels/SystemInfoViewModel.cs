using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class SystemInfoViewModel : AsyncActivatableViewModel
{
    private const string UnavailableStatus = "Kontrol Edilemedi";
    private readonly ISystemInformationService _systemInformationService;
    private readonly IUpdateOverviewService _updateOverviewService;
    private readonly ISystemHealthService _systemHealthService;
    private readonly IWallpaperService _wallpaperService;
    private readonly RelayCommand _showSystemStatusDetailsCommand;
    private readonly RelayCommand _showPerformanceStatusDetailsCommand;
    private readonly SynchronizationContext _uiContext;
    private string? _loadingMessage;
    private string? _deviceName;
    private string? _deviceSubtitle;
    private string? _userName;
    private string? _userSubtitle;
    private string? _operatingSystem;
    private string? _osVersion;
    private string? _uptime;
    private string? _lastBoot;
    private string? _systemStatus = UnavailableStatus;
    private string? _securityStatus = UnavailableStatus;
    private string? _performanceStatus = UnavailableStatus;
    private string? _systemStatusDetail;
    private string? _performanceStatusDetail;
    private ImageSource? _wallpaperImage;
    private Brush _systemStatusBrush;
    private Brush _securityStatusBrush;
    private Brush _performanceStatusBrush;
    private volatile bool _wallpaperActive;

    public SystemInfoViewModel(
        ISystemInformationService systemInformationService,
        IUpdateOverviewService updateOverviewService,
        ISystemHealthService systemHealthService,
        IWallpaperService wallpaperService)
    {
        _systemInformationService = systemInformationService
            ?? throw new ArgumentNullException(nameof(systemInformationService));
        _updateOverviewService = updateOverviewService
            ?? throw new ArgumentNullException(nameof(updateOverviewService));
        _systemHealthService = systemHealthService
            ?? throw new ArgumentNullException(nameof(systemHealthService));
        _wallpaperService = wallpaperService
            ?? throw new ArgumentNullException(nameof(wallpaperService));
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _systemStatusBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _securityStatusBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _performanceStatusBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _showSystemStatusDetailsCommand = new RelayCommand(
            _ => ShowStatusDetails("Sistem Durumu", SystemStatusDetail));
        _showPerformanceStatusDetailsCommand = new RelayCommand(
            _ => ShowStatusDetails("Performans", PerformanceStatusDetail));
        ApplyHealth(_systemHealthService.Current);
        ApplySecurityOverview(_updateOverviewService.Current);
    }

    public string? LoadingMessage { get => _loadingMessage; private set => SetProperty(ref _loadingMessage, value); }
    public string? DeviceName { get => _deviceName; private set => SetProperty(ref _deviceName, value); }
    public string? DeviceSubtitle { get => _deviceSubtitle; private set => SetProperty(ref _deviceSubtitle, value); }
    public string? UserName { get => _userName; private set => SetProperty(ref _userName, value); }
    public string? UserSubtitle { get => _userSubtitle; private set => SetProperty(ref _userSubtitle, value); }
    public string? OperatingSystem { get => _operatingSystem; private set => SetProperty(ref _operatingSystem, value); }
    public string? OsVersion { get => _osVersion; private set => SetProperty(ref _osVersion, value); }
    public string? Uptime { get => _uptime; private set => SetProperty(ref _uptime, value); }
    public string? LastBoot { get => _lastBoot; private set => SetProperty(ref _lastBoot, value); }
    public string? SystemStatus { get => _systemStatus; private set => SetProperty(ref _systemStatus, value); }
    public string? SecurityStatus { get => _securityStatus; private set => SetProperty(ref _securityStatus, value); }
    public string? PerformanceStatus { get => _performanceStatus; private set => SetProperty(ref _performanceStatus, value); }
    public string? SystemStatusDetail { get => _systemStatusDetail; private set => SetProperty(ref _systemStatusDetail, value); }
    public string? PerformanceStatusDetail { get => _performanceStatusDetail; private set => SetProperty(ref _performanceStatusDetail, value); }
    public ICommand ShowSystemStatusDetailsCommand => _showSystemStatusDetailsCommand;
    public ICommand ShowPerformanceStatusDetailsCommand => _showPerformanceStatusDetailsCommand;
    public ImageSource? WallpaperImage { get => _wallpaperImage; private set => SetProperty(ref _wallpaperImage, value); }
    public Brush SystemStatusBrush { get => _systemStatusBrush; private set => SetProperty(ref _systemStatusBrush, value); }
    public Brush SecurityStatusBrush { get => _securityStatusBrush; private set => SetProperty(ref _securityStatusBrush, value); }
    public Brush PerformanceStatusBrush { get => _performanceStatusBrush; private set => SetProperty(ref _performanceStatusBrush, value); }

    public ObservableCollection<DetailItemViewModel> LeftDetails { get; } = [];
    public ObservableCollection<DetailItemViewModel> RightDetails { get; } = [];

    protected override void OnActivating()
    {
        _wallpaperActive = true;
        _wallpaperService.WallpaperChanged -= OnWallpaperChanged;
        _wallpaperService.WallpaperChanged += OnWallpaperChanged;
        LoadingMessage = "Bilgiler yükleniyor...";
        ApplyHealth(_systemHealthService.Current);
        ApplySecurityOverview(_updateOverviewService.Current);
        _updateOverviewService.EnsureRefreshStarted();
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        Task systemTask = LoadSystemInformationAsync(cancellationToken);
        Task securityTask = LoadSecurityOverviewAsync(cancellationToken);
        RefreshWallpaper(cancellationToken);
        await Task.WhenAll(systemTask, securityTask).ConfigureAwait(false);
    }

    protected override void OnDeactivating()
    {
        _wallpaperActive = false;
        _wallpaperService.WallpaperChanged -= OnWallpaperChanged;
    }

    protected override ValueTask OnDisposedAsync()
    {
        _wallpaperActive = false;
        _wallpaperService.WallpaperChanged -= OnWallpaperChanged;
        WallpaperImage = null;
        return ValueTask.CompletedTask;
    }

    protected override void OnActivationFailed(Exception exception)
    {
        _uiContext.Post(
            _ => LoadingMessage = "Sistem bilgilerinin bir bölümü alınamadı.",
            null);
    }

    private async Task LoadSystemInformationAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            SystemInformationSnapshot snapshot = await _systemInformationService
                .GetDetailedInformationAsync(cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            _uiContext.Post(
                static state =>
                {
                    var update = (SystemInfoUpdate)state!;
                    if (!update.ViewModel.IsDisposed &&
                        !update.CancellationToken.IsCancellationRequested)
                    {
                        update.ViewModel.ApplySnapshot(update.Snapshot);
                    }
                },
                new SystemInfoUpdate(this, snapshot, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            _uiContext.Post(
                _ => LoadingMessage = "Sistem bilgileri alınamadı.",
                null);
        }
    }

    private async Task LoadSecurityOverviewAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            UpdateOverview overview = _updateOverviewService.Current ??
                await _updateOverviewService
                    .RefreshAsync(cancellationToken)
                    .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _uiContext.Post(
                static state =>
                {
                    var update = (SecurityUpdate)state!;
                    if (!update.ViewModel.IsDisposed &&
                        !update.CancellationToken.IsCancellationRequested)
                    {
                        update.ViewModel.ApplySecurityOverview(update.Overview);
                    }
                },
                new SecurityUpdate(this, overview, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Sistem bilgileri kullanılabilir kalır; güvenlik bilinmiyor olarak gösterilir.
        }
    }

    private void ApplySnapshot(SystemInformationSnapshot snapshot)
    {
        DeviceName = snapshot.Summary.ComputerName;
        DeviceSubtitle = JoinNonEmpty(
            snapshot.SystemManufacturer,
            snapshot.SystemModel);
        UserName = snapshot.UserName;
        UserSubtitle = snapshot.UserDomain;
        OperatingSystem = snapshot.Summary.OperatingSystemName;
        OsVersion = JoinNonEmpty(
            snapshot.Summary.WindowsVersion,
            Prefix(snapshot.Summary.WindowsBuild, "Build "));
        Uptime = FormatUptime(snapshot.Summary.Uptime);
        LastBoot = snapshot.Summary.LastBootTime.ToLocalTime()
            .ToString("g", CultureInfo.CurrentCulture);

        Replace(
            LeftDetails,
            new DetailItemViewModel { Label = "Bilgisayar Adı", Value = snapshot.Summary.ComputerName },
            new DetailItemViewModel { Label = "Kullanıcı", Value = JoinUser(snapshot.UserDomain, snapshot.UserName) },
            new DetailItemViewModel { Label = "İşletim Sistemi", Value = snapshot.Summary.OperatingSystemName },
            new DetailItemViewModel { Label = "Windows Sürümü", Value = snapshot.Summary.WindowsVersion },
            new DetailItemViewModel { Label = "Windows Build", Value = snapshot.Summary.WindowsBuild },
            new DetailItemViewModel { Label = "Sistem Türü", Value = snapshot.SystemArchitecture },
            new DetailItemViewModel { Label = "Sistem Üreticisi", Value = snapshot.SystemManufacturer },
            new DetailItemViewModel { Label = "Sistem Modeli", Value = snapshot.SystemModel },
            new DetailItemViewModel { Label = "Sistem Diski", Value = snapshot.SystemDrive },
            new DetailItemViewModel { Label = "Son Başlatma", Value = FormatDate(snapshot.Summary.LastBootTime) });

        Replace(
            RightDetails,
            new DetailItemViewModel { Label = "İşlemci", Value = snapshot.ProcessorModel },
            new DetailItemViewModel { Label = "Çekirdek / İş Parçacığı", Value = FormatCoreCounts(snapshot.PhysicalCoreCount, snapshot.LogicalProcessorCount) },
            new DetailItemViewModel { Label = "Maksimum CPU Hızı", Value = FormatClock(snapshot.MaximumClockSpeedMhz) },
            new DetailItemViewModel { Label = "Toplam RAM", Value = FormatBytes(snapshot.TotalMemoryBytes) },
            new DetailItemViewModel { Label = "Kullanılabilir RAM", Value = FormatBytes(snapshot.AvailableMemoryBytes) },
            new DetailItemViewModel { Label = "Anakart", Value = JoinNonEmpty(snapshot.BaseboardManufacturer, snapshot.BaseboardModel) },
            new DetailItemViewModel { Label = "BIOS", Value = JoinNonEmpty(snapshot.BiosManufacturer, snapshot.BiosVersion) },
            new DetailItemViewModel { Label = "BIOS Tarihi", Value = FormatDate(snapshot.BiosReleaseDate) },
            new DetailItemViewModel { Label = "RAM Yuvaları", Value = FormatSlotCounts(snapshot.TotalMemorySlotCount, snapshot.MemoryModules.Count) },
            new DetailItemViewModel { Label = "Ağ Bağdaştırıcısı", Value = snapshot.NetworkAdapterName },
            new DetailItemViewModel { Label = "Yerel IPv4", Value = snapshot.LocalIpv4Address },
            new DetailItemViewModel { Label = "MAC Adresi", Value = snapshot.MacAddress });

        LoadingMessage = null;
    }

    private void ApplySecurityOverview(UpdateOverview? overview)
    {
        SecurityEvaluation? evaluation = overview is null
            ? null
            : SecurityStatusPolicy.Evaluate(overview.SecurityStatus);
        SecurityStatus = evaluation?.StatusText ?? UnavailableStatus;
        SecurityStatusBrush = evaluation?.Level switch
        {
            SecurityEvaluationLevel.Good => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            SecurityEvaluationLevel.Warning => ResolveBrush("WarningBrush", Brushes.Orange),
            _ => ResolveBrush("MutedTextBrush", Brushes.SlateGray)
        };
    }

    private void ApplyHealth(SystemHealthSnapshot? health)
    {
        SystemStatus = health?.Status ?? UnavailableStatus;
        PerformanceStatus = health?.PerformanceStatus ?? UnavailableStatus;
        SystemStatusDetail = CreateStatusDetail(
            health?.ActiveFindings,
            health?.SystemStatusResult.Explanation);
        PerformanceStatusDetail = CreateStatusDetail(
            health?.ActiveFindings.Where(finding => HealthScorePolicy.AffectsPerformance(finding.Category)),
            health?.PerformanceStatusResult.Explanation);
        SystemStatusBrush = ResolveHealthBrush(health?.SystemStatusResult.Level);
        PerformanceStatusBrush = ResolveHealthBrush(
            health?.PerformanceStatusResult.Level);
    }

    private static string? CreateStatusDetail(
        IEnumerable<DiagnosticResult>? findings,
        string? fallback)
    {
        DiagnosticResult? finding = findings?.FirstOrDefault();
        if (finding is null)
        {
            return fallback;
        }

        var detail = new System.Text.StringBuilder()
            .Append(finding.Title)
            .AppendLine()
            .Append(finding.Description);
        if (!string.IsNullOrWhiteSpace(finding.CurrentValue))
        {
            detail.AppendLine().Append("Mevcut değer: ").Append(finding.CurrentValue);
        }

        if (!string.IsNullOrWhiteSpace(finding.Recommendation.Text))
        {
            detail.AppendLine().Append("Öneri: ").Append(finding.Recommendation.Text);
        }

        return detail.ToString();
    }

    private static void ShowStatusDetails(string title, string? detail)
    {
        MessageBox.Show(
            Application.Current?.MainWindow,
            string.IsNullOrWhiteSpace(detail)
                ? "Bu durum için ek ayrıntı henüz hazır değil."
                : string.Join(Environment.NewLine, detail.Split('\n').Select(line =>
                {
                    string text = line.TrimEnd('\r');
                    foreach (string prefix in new[] { "Mevcut değer: ", "Öneri: " })
                        if (text.StartsWith(prefix, StringComparison.Ordinal))
                            return string.Format(LocalizedText.Translate(prefix + "{0}"), LocalizedText.Translate(text[prefix.Length..]));
                    return LocalizedText.Translate(text);
                })),
            LocalizedText.Translate(title),
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void OnWallpaperChanged(object? sender, EventArgs e) =>
        RefreshWallpaper(CancellationToken.None);

    private void RefreshWallpaper(CancellationToken cancellationToken)
    {
        if (!_wallpaperActive || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        _ = RefreshWallpaperAsync(cancellationToken);
    }

    private async Task RefreshWallpaperAsync(CancellationToken cancellationToken)
    {
        try
        {
            ImageSource? wallpaperImage = await Task.Run(
                    () => LoadWallpaperImage(
                        _wallpaperService.GetPrimaryWallpaperPath()),
                    cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _uiContext.Post(
                static state =>
                {
                    var update = (WallpaperUpdate)state!;
                    if (!update.ViewModel.IsDisposed &&
                        update.ViewModel._wallpaperActive &&
                        !update.CancellationToken.IsCancellationRequested)
                    {
                        update.ViewModel.WallpaperImage = update.WallpaperImage;
                    }
                },
                new WallpaperUpdate(this, wallpaperImage, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Sayfadan ayrılırken duvar kâğıdı yüklemesi iptal edilir.
        }
        catch (Exception exception)
        {
            Trace.TraceWarning($"Duvar kâğıdı önizlemesi yüklenemedi: {exception}");
        }
    }

    private static ImageSource? LoadWallpaperImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 640;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private static Brush ResolveHealthBrush(SystemHealthStatusLevel? level) => level switch
    {
        SystemHealthStatusLevel.Good => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
        SystemHealthStatusLevel.Attention => ResolveBrush("WarningBrush", Brushes.Orange),
        SystemHealthStatusLevel.High => ResolveBrush("HighBrush", Brushes.OrangeRed),
        SystemHealthStatusLevel.Critical => ResolveBrush("CriticalBrush", Brushes.Red),
        _ => ResolveBrush("MutedTextBrush", Brushes.SlateGray)
    };

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private static void Replace(
        ObservableCollection<DetailItemViewModel> target,
        params DetailItemViewModel[] values)
    {
        target.Clear();
        foreach (DetailItemViewModel value in values)
        {
            target.Add(value);
        }
    }

    private static string? FormatBytes(ulong? bytes) =>
        bytes.HasValue
            ? string.Format(
                CultureInfo.CurrentCulture,
                "{0:N1} GB",
                bytes.Value / 1_073_741_824D)
            : null;

    private static string FormatUptime(TimeSpan uptime) =>
        uptime.Days > 0
            ? $"{uptime.Days} gün {uptime.Hours} sa {uptime.Minutes} dk"
            : $"{uptime.Hours} sa {uptime.Minutes} dk";

    private static string? FormatCoreCounts(uint? cores, uint? logicalProcessors) =>
        cores.HasValue || logicalProcessors.HasValue
            ? $"{cores?.ToString(CultureInfo.CurrentCulture) ?? "--"} / {logicalProcessors?.ToString(CultureInfo.CurrentCulture) ?? "--"}"
            : null;

    private static string? FormatClock(uint? clockMhz) =>
        clockMhz.HasValue
            ? string.Format(
                CultureInfo.CurrentCulture,
                "{0:N2} GHz",
                clockMhz.Value / 1000D)
            : null;

    private static string? FormatSlotCounts(uint? totalSlots, int usedSlots) =>
        totalSlots.HasValue
            ? $"{usedSlots} / {totalSlots.Value} kullanılıyor"
            : usedSlots > 0
                ? $"{usedSlots} kullanılıyor"
                : null;

    private static string? JoinUser(string? domain, string? userName) =>
        string.IsNullOrWhiteSpace(userName)
            ? null
            : string.IsNullOrWhiteSpace(domain)
                ? userName
                : $"{domain}\\{userName}";

    private static string? JoinNonEmpty(params string?[] values)
    {
        string result = string.Join(
            " • ",
            values.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static string? Prefix(string? value, string prefix) =>
        string.IsNullOrWhiteSpace(value) ? null : $"{prefix}{value}";

    private static string? FormatDate(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString(
            "g",
            CultureInfo.CurrentCulture);

    private sealed record SystemInfoUpdate(
        SystemInfoViewModel ViewModel,
        SystemInformationSnapshot Snapshot,
        CancellationToken CancellationToken);

    private sealed record SecurityUpdate(
        SystemInfoViewModel ViewModel,
        UpdateOverview Overview,
        CancellationToken CancellationToken);

    private sealed record WallpaperUpdate(
        SystemInfoViewModel ViewModel,
        ImageSource? WallpaperImage,
        CancellationToken CancellationToken);
}
