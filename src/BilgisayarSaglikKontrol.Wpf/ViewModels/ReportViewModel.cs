using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class ReportViewModel : AsyncActivatableViewModel
{
    private readonly IReportDataCollector _reportDataCollector;
    private readonly IPdfReportService _pdfReportService;
    private readonly IReportUserInteractionService _interactionService;
    private readonly SynchronizationContext _uiContext;
    private readonly RelayCommand _refreshCommand;
    private readonly RelayCommand _createPdfCommand;
    private readonly RelayCommand _cancelCommand;
    private readonly RelayCommand _openLastReportCommand;
    private CancellationTokenSource? _pageCancellation;
    private CancellationTokenSource? _operationCancellation;
    private Task _runningOperation = Task.CompletedTask;
    private bool _isBusy;
    private string? _statusMessage;
    private string? _deviceName;
    private string? _reportDate;
    private string? _diskSummary;
    private string? _speedTestSummary;
    private string? _temperatureSummary;
    private string? _updateSummary;
    private string? _securitySummary;
    private string? _healthSummary;
    private string? _lastReportPath;

    public ReportViewModel(
        IReportDataCollector reportDataCollector,
        IPdfReportService pdfReportService,
        IReportUserInteractionService interactionService)
    {
        _reportDataCollector = reportDataCollector;
        _pdfReportService = pdfReportService;
        _interactionService = interactionService;
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _refreshCommand = new RelayCommand(
            _ => StartOperation(() => RefreshPreviewAsync(true)),
            _ => !IsBusy);
        _createPdfCommand = new RelayCommand(
            _ => StartOperation(CreatePdfAsync),
            _ => !IsBusy);
        _cancelCommand = new RelayCommand(
            _ => CancelOperation(),
            _ => IsBusy && _operationCancellation is not null);
        _openLastReportCommand = new RelayCommand(
            _ => OpenLastReport(),
            _ => !string.IsNullOrWhiteSpace(LastReportPath) && File.Exists(LastReportPath));

        Contents =
        [
            new("Sistem Bilgileri", "Windows, cihaz, BIOS ve donanım ayrıntıları", "\uE7F8"),
            new("CPU / RAM", "Anlık performans, fiziksel bellek ve işlem tablosu", "\uE950"),
            new("Disk", "Kapasite, doluluk ve merkezi eşik durumu", "\uEDA2"),
            new("Ağ", "Adaptör, IP, DNS ve bağlantı testleri", "\uE774"),
            new("Hız Testi", "Son gerçek Ookla sonucu ve geçmiş", "\uE9D9"),
            new("Sıcaklık", "Mevcut CPU/GPU sensör örneği", "\uE7A3"),
            new("Güncellemeler", "Windows Update, BIOS ve yüklü sürücüler", "\uE895"),
            new("Güvenlik", "Antivirüs, Defender ve firewall profilleri", "\uE83D")
        ];
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public string? StatusMessage { get => _statusMessage; private set => SetProperty(ref _statusMessage, value); }
    public string? DeviceName { get => _deviceName; private set => SetProperty(ref _deviceName, value); }
    public string? ReportDate { get => _reportDate; private set => SetProperty(ref _reportDate, value); }
    public string? DiskSummary { get => _diskSummary; private set => SetProperty(ref _diskSummary, value); }
    public string? SpeedTestSummary { get => _speedTestSummary; private set => SetProperty(ref _speedTestSummary, value); }
    public string? TemperatureSummary { get => _temperatureSummary; private set => SetProperty(ref _temperatureSummary, value); }
    public string? UpdateSummary { get => _updateSummary; private set => SetProperty(ref _updateSummary, value); }
    public string? SecuritySummary { get => _securitySummary; private set => SetProperty(ref _securitySummary, value); }
    public string? HealthSummary { get => _healthSummary; private set => SetProperty(ref _healthSummary, value); }

    public string? LastReportPath
    {
        get => _lastReportPath;
        private set
        {
            if (SetProperty(ref _lastReportPath, value))
            {
                _openLastReportCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public ObservableCollection<ReportContentItemViewModel> Contents { get; }
    public ICommand RefreshCommand => _refreshCommand;
    public ICommand CreatePdfCommand => _createPdfCommand;
    public ICommand CancelCommand => _cancelCommand;
    public ICommand OpenLastReportCommand => _openLastReportCommand;

    protected override void OnActivating()
    {
        _pageCancellation?.Dispose();
        _pageCancellation = new CancellationTokenSource();
    }

    protected override Task OnActivatedAsync(CancellationToken cancellationToken) =>
        RefreshPreviewAsync(false, cancellationToken);

    protected override void OnDeactivating()
    {
        _operationCancellation?.Cancel();
        _pageCancellation?.Cancel();
    }

    protected override async ValueTask OnDisposedAsync()
    {
        _operationCancellation?.Cancel();
        _pageCancellation?.Cancel();
        try
        {
            await _runningOperation.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Sayfa kapanışında beklenen iptal yolu.
        }
        _operationCancellation?.Dispose();
        _operationCancellation = null;
        _pageCancellation?.Dispose();
        _pageCancellation = null;
    }

    protected override void OnActivationFailed(Exception exception)
    {
        Trace.TraceError($"Rapor ekranı hazırlanamadı: {exception}");
        PostToUi(() =>
        {
            IsBusy = false;
            StatusMessage = "Rapor önizleme bilgileri hazırlanamadı.";
        });
    }

    private async Task RefreshPreviewAsync(
        bool refreshUpdateData,
        CancellationToken cancellationToken = default)
    {
        CancellationTokenSource? linkedOwner = null;
        if (cancellationToken == default)
        {
            linkedOwner = CreateOperationCancellation();
            cancellationToken = linkedOwner.Token;
        }

        PostToUi(() =>
        {
            IsBusy = true;
            StatusMessage = refreshUpdateData
                ? "Rapor verileri ve Windows Update yenileniyor..."
                : "Rapor önizleme verileri hazırlanıyor...";
        });
        try
        {
            SystemHealthReport report = await _reportDataCollector
                .CollectAsync(refreshUpdateData, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            PostToUi(() =>
            {
                ApplyPreview(report);
                StatusMessage = report.CollectionNotes.Count == 0
                    ? "Rapor verileri hazır."
                    : "Rapor verileri hazır; bazı bileşenler alınamadı.";
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            PostToUi(() => StatusMessage = "Rapor veri toplama işlemi iptal edildi.");
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Rapor önizleme veri toplama hatası: {exception}");
            PostToUi(() => StatusMessage = "Rapor verileri hazırlanamadı.");
        }
        finally
        {
            linkedOwner?.Dispose();
            ClearOperationCancellation(linkedOwner);
            PostToUi(() => IsBusy = false);
        }
    }

    private async Task CreatePdfAsync()
    {
        using CancellationTokenSource cancellation = CreateOperationCancellation();
        CancellationToken token = cancellation.Token;
        PostToUi(() =>
        {
            IsBusy = true;
            StatusMessage = "PDF raporu için güncel sistem verileri toplanıyor...";
        });

        try
        {
            SystemHealthReport report = await _reportDataCollector
                .CollectAsync(false, token)
                .ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            PostToUi(() => ApplyPreview(report));

            string suggestedFileName =
                $"Bilgisayar-Saglik-Raporu_{report.Metadata.CreatedAt:yyyy-MM-dd_HH-mm-ss}.pdf";
            string? path = await InvokeOnUiAsync(
                    () => _interactionService.SelectSavePath(suggestedFileName))
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(path))
            {
                PostToUi(() => StatusMessage = "PDF kaydetme işlemi kullanıcı tarafından iptal edildi.");
                return;
            }

            PostToUi(() => StatusMessage = "Profesyonel PDF raporu oluşturuluyor...");
            await _pdfReportService.CreateAsync(report, path, token)
                .ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            PostToUi(() =>
            {
                LastReportPath = path;
                StatusMessage = $"PDF raporu oluşturuldu: {Path.GetFileName(path)}";
            });
            bool open = await InvokeOnUiAsync(
                    () => _interactionService.ConfirmOpenReport(path))
                .ConfigureAwait(false);
            if (open)
            {
                await InvokeOnUiAsync(() => _interactionService.OpenReport(path))
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            PostToUi(() => StatusMessage = "PDF raporu oluşturma işlemi iptal edildi.");
        }
        catch (Exception exception)
        {
            Trace.TraceError($"PDF raporu oluşturma hatası: {exception}");
            PostToUi(() => StatusMessage = "PDF raporu oluşturulamadı.");
            await InvokeOnUiAsync(
                    () =>
                    {
                        _interactionService.ShowError(
                            "PDF raporu oluşturulamadı. Ayrıntılar tanılama günlüğüne kaydedildi.");
                        return true;
                    })
                .ConfigureAwait(false);
        }
        finally
        {
            ClearOperationCancellation(cancellation);
            PostToUi(() => IsBusy = false);
        }
    }

    private void ApplyPreview(SystemHealthReport report)
    {
        DeviceName = report.Metadata.ComputerName;
        ReportDate = report.Metadata.CreatedAt.ToLocalTime().ToString(
            "g",
            CultureInfo.CurrentCulture);
        DiskSummary = report.Disks.Items.Count == 0
            ? null
            : $"{report.Disks.Items.Count} disk";
        SpeedTestSummary = report.SpeedTest.Latest is null
            ? "Geçmiş yok"
            : $"{report.SpeedTest.Latest.DownloadMbps:0.##} / {report.SpeedTest.Latest.UploadMbps:0.##} Mbps";
        TemperatureSummary = FormatTemperaturePreview(report.Temperature);
        UpdateSummary = report.Updates.State switch
        {
            WindowsUpdateQueryState.Succeeded when report.Updates.PendingUpdateCount == 0 =>
                "Bekleyen yok",
            WindowsUpdateQueryState.Succeeded =>
                $"{report.Updates.PendingUpdateCount} bekliyor",
            WindowsUpdateQueryState.Failed => "Kontrol edilemedi",
            _ => null
        };
        SecuritySummary = report.Security.Evaluation;
        HealthSummary = report.Health is null
            ? null
            : $"{report.Health.Score} / 100 - {report.Health.Status} ({report.Health.ActiveFindingCount} aktif)";
    }

    private void StartOperation(Func<Task> operation)
    {
        if (!_runningOperation.IsCompleted || IsBusy || IsDisposed)
        {
            return;
        }
        _runningOperation = operation();
    }

    private CancellationTokenSource CreateOperationCancellation()
    {
        CancellationToken pageToken = _pageCancellation?.Token ?? CancellationToken.None;
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(pageToken);
        _operationCancellation = cancellation;
        RaiseCommandStates();
        return cancellation;
    }

    private void ClearOperationCancellation(CancellationTokenSource? cancellation)
    {
        if (cancellation is not null && ReferenceEquals(_operationCancellation, cancellation))
        {
            _operationCancellation = null;
        }
    }

    private void CancelOperation()
    {
        StatusMessage = "Rapor işlemi iptal ediliyor...";
        _operationCancellation?.Cancel();
        RaiseCommandStates();
    }

    private void OpenLastReport()
    {
        string? path = LastReportPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            _interactionService.OpenReport(path);
        }
    }

    private void RaiseCommandStates()
    {
        _refreshCommand.RaiseCanExecuteChanged();
        _createPdfCommand.RaiseCanExecuteChanged();
        _cancelCommand.RaiseCanExecuteChanged();
        _openLastReportCommand.RaiseCanExecuteChanged();
    }

    private void PostToUi(Action action) =>
        _uiContext.Post(static state => ((Action)state!).Invoke(), action);

    private static async Task<T> InvokeOnUiAsync<T>(Func<T> action)
    {
        Dispatcher dispatcher = Application.Current?.Dispatcher
            ?? Dispatcher.CurrentDispatcher;
        if (dispatcher.CheckAccess())
        {
            return action();
        }
        return await dispatcher.InvokeAsync(action).Task.ConfigureAwait(false);
    }

    private static string FormatTemperaturePreview(TemperatureSection section)
    {
        string[] values =
        [
            section.CpuCelsius.HasValue ? $"CPU {section.CpuCelsius:0.0} °C" : string.Empty,
            section.GpuCelsius.HasValue ? $"GPU {section.GpuCelsius:0.0} °C" : string.Empty
        ];
        string result = string.Join(" / ", values.Where(value => value.Length > 0));
        return string.IsNullOrWhiteSpace(result) ? "Sensör verisi yok" : result;
    }
}

public sealed record ReportContentItemViewModel(
    string Title,
    string Description,
    string IconGlyph);
