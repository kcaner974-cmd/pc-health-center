using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using BilgisayarSaglikKontrol;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class SpeedTestViewModel : AsyncActivatableViewModel
{
    private readonly SpeedTestService _speedTestService;
    private readonly SynchronizationContext _uiContext;
    private readonly RelayCommand _startTestCommand;
    private readonly RelayCommand _cancelTestCommand;
    private CancellationTokenSource? _pageCancellation;
    private CancellationTokenSource? _testCancellation;
    private Task _runningTestTask = Task.CompletedTask;
    private SpeedTestService.SpeedTestToolInfo? _tool;
    private double? _pingMs;
    private double? _jitterMs;
    private double? _downloadMbps;
    private double? _uploadMbps;
    private double? _packetLossPercentage;
    private string? _provider;
    private string? _server;
    private string? _serverDistance;
    private string? _protocol;
    private string? _statusMessage;
    private bool _isBusy;
    private bool _showOfficialDownload;

    public SpeedTestViewModel(SpeedTestService speedTestService)
    {
        _speedTestService = speedTestService
            ?? throw new ArgumentNullException(nameof(speedTestService));
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _startTestCommand = new RelayCommand(
            _ => StartTrackedTest(),
            _ => _tool is not null && !IsBusy);
        _cancelTestCommand = new RelayCommand(
            _ => CancelTest(),
            _ => _testCancellation is not null && IsBusy);
        OpenOfficialDownloadCommand = new RelayCommand(_ => OpenOfficialDownloadPage());
    }

    public double? PingMs
    {
        get => _pingMs;
        private set => SetProperty(ref _pingMs, value);
    }

    public double? JitterMs
    {
        get => _jitterMs;
        private set => SetProperty(ref _jitterMs, value);
    }

    public double? DownloadMbps
    {
        get => _downloadMbps;
        private set => SetProperty(ref _downloadMbps, value);
    }

    public double? UploadMbps
    {
        get => _uploadMbps;
        private set => SetProperty(ref _uploadMbps, value);
    }

    public double? PacketLossPercentage
    {
        get => _packetLossPercentage;
        private set => SetProperty(ref _packetLossPercentage, value);
    }

    public string? Provider
    {
        get => _provider;
        private set => SetProperty(ref _provider, value);
    }

    public string? Server
    {
        get => _server;
        private set => SetProperty(ref _server, value);
    }

    public string? ServerDistance
    {
        get => _serverDistance;
        private set => SetProperty(ref _serverDistance, value);
    }

    public string? Protocol
    {
        get => _protocol;
        private set => SetProperty(ref _protocol, value);
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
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

    public bool ShowOfficialDownload
    {
        get => _showOfficialDownload;
        private set => SetProperty(ref _showOfficialDownload, value);
    }

    public ICommand StartTestCommand => _startTestCommand;
    public ICommand CancelTestCommand => _cancelTestCommand;
    public ICommand OpenOfficialDownloadCommand { get; }
    public ObservableCollection<ChartPointViewModel> HistoryChart { get; } = [];
    public ObservableCollection<SpeedTestHistoryItemViewModel> RecentTests { get; } = [];

    protected override void OnActivating()
    {
        _pageCancellation?.Dispose();
        _pageCancellation = new CancellationTokenSource();
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        PostToUi(() =>
        {
            IsBusy = true;
            StatusMessage = "Hız testi aracı ve geçmiş kontrol ediliyor...";
        });

        try
        {
            string? historyError = null;
            try
            {
                await LoadHistoryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                Trace.TraceError($"Hız testi geçmişi yüklenemedi: {exception}");
                historyError = "Hız testi geçmişi okunamadı.";
            }

            string? toolError = null;
            try
            {
                if (_tool is null)
                {
                    _tool = await _speedTestService.FindToolAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _tool = null;
                Trace.TraceError($"Ookla CLI doğrulanamadı: {exception}");
                toolError = exception is InvalidOperationException
                    ? exception.Message
                    : "Ookla Speedtest CLI kullanılamıyor.";
            }

            PostToUi(() =>
            {
                ShowOfficialDownload = _tool is null;
                Protocol = _tool?.JsonMode switch
                {
                    SpeedTestService.SpeedTestJsonMode.OoklaFormat => "Ookla CLI JSON",
                    SpeedTestService.SpeedTestJsonMode.JsonSwitch => "Speedtest CLI JSON",
                    _ => null
                };
                StatusMessage = toolError ??
                    (_tool is null
                        ? "Ookla Speedtest CLI bulunamadı."
                        : historyError ?? "Hız testi aracı hazır.");
                RaiseCommandStates();
            });
        }
        finally
        {
            PostToUi(() => IsBusy = false);
        }
    }

    protected override void OnDeactivating()
    {
        _testCancellation?.Cancel();
        _pageCancellation?.Cancel();
    }

    protected override async ValueTask OnDisposedAsync()
    {
        _testCancellation?.Cancel();
        _pageCancellation?.Cancel();
        try
        {
            await _runningTestTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Hız testi kapanış nedeniyle iptal edildi.
        }
        _testCancellation?.Dispose();
        _testCancellation = null;
        _pageCancellation?.Dispose();
        _pageCancellation = null;
    }

    protected override void OnActivationFailed(Exception exception)
    {
        PostToUi(() =>
        {
            IsBusy = false;
            StatusMessage = "Hız testi ekranı hazırlanamadı.";
        });
    }

    private async Task StartTestAsync()
    {
        SpeedTestService.SpeedTestToolInfo? tool = _tool;
        CancellationTokenSource? pageCancellation = _pageCancellation;
        if (tool is null || pageCancellation is null || IsBusy || IsDisposed)
        {
            return;
        }

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            pageCancellation.Token);
        _testCancellation = cancellation;
        IsBusy = true;
        StatusMessage = "İnternet hız testi yapılıyor...";
        RaiseCommandStates();

        try
        {
            SpeedTestResult result = await Task.Run(
                    () => _speedTestService.RunAsync(tool, cancellation.Token),
                    CancellationToken.None)
                .ConfigureAwait(false);
            PostToUi(() => ApplyResult(result));
            await LoadHistoryAsync(cancellation.Token).ConfigureAwait(false);
            PostToUi(() => StatusMessage = "Hız testi tamamlandı.");
        }
        catch (OperationCanceledException)
        {
            PostToUi(() => StatusMessage = "Hız testi iptal edildi.");
        }
        catch (InvalidOperationException exception)
        {
            PostToUi(() => StatusMessage = exception.Message);
        }
        catch (Exception exception)
        {
            Trace.TraceError($"WPF hız testi başarısız oldu: {exception}");
            PostToUi(() =>
                StatusMessage = "Hız testi beklenmeyen bir nedenle tamamlanamadı.");
        }
        finally
        {
            if (ReferenceEquals(_testCancellation, cancellation))
            {
                _testCancellation = null;
            }
            cancellation.Dispose();
            PostToUi(() =>
            {
                IsBusy = false;
                RaiseCommandStates();
            });
        }
    }

    private void StartTrackedTest()
    {
        if (_runningTestTask.IsCompleted)
        {
            _runningTestTask = StartTestAsync();
        }
    }

    private void CancelTest()
    {
        StatusMessage = "Hız testi iptal ediliyor...";
        _testCancellation?.Cancel();
        RaiseCommandStates();
    }

    private async Task LoadHistoryAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<SpeedTestResult> history = await _speedTestService
            .LoadHistoryAsync(cancellationToken)
            .ConfigureAwait(false);
        PostToUi(() => ApplyHistory(history));
    }

    private void ApplyHistory(IReadOnlyList<SpeedTestResult> history)
    {
        SpeedTestResult? latest = history
            .OrderByDescending(result => result.TestDate)
            .FirstOrDefault();
        if (latest is not null)
        {
            ApplyResult(latest);
        }

        ReplaceItems(
            RecentTests,
            history
                .OrderByDescending(result => result.TestDate)
                .Take(5)
                .Select(result => new SpeedTestHistoryItemViewModel
                {
                    Timestamp = result.TestDate.ToString(
                        "g",
                        CultureInfo.CurrentCulture),
                    Download = $"{result.DownloadMbps:0.00}",
                    Upload = $"{result.UploadMbps:0.00}",
                    Ping = $"{result.PingMs:0.00}"
                }));
        ReplaceItems(
            HistoryChart,
            history
                .OrderBy(result => result.TestDate)
                .Select(result => new ChartPointViewModel
                {
                    Timestamp = new DateTimeOffset(result.TestDate),
                    PrimaryValue = result.DownloadMbps,
                    SecondaryValue = result.UploadMbps
                }));
    }

    private void ApplyResult(SpeedTestResult result)
    {
        PingMs = Math.Round(result.PingMs, 2);
        JitterMs = Math.Round(result.JitterMs, 2);
        DownloadMbps = Math.Round(result.DownloadMbps, 2);
        UploadMbps = Math.Round(result.UploadMbps, 2);
        PacketLossPercentage = result.PacketLossPercent.HasValue
            ? Math.Round(result.PacketLossPercent.Value, 2)
            : null;
        Provider = string.IsNullOrWhiteSpace(result.InternetServiceProvider)
            ? null
            : result.InternetServiceProvider;
        Server = string.IsNullOrWhiteSpace(result.Server) ? null : result.Server;
    }

    private void RaiseCommandStates()
    {
        _startTestCommand.RaiseCanExecuteChanged();
        _cancelTestCommand.RaiseCanExecuteChanged();
    }

    private static void OpenOfficialDownloadPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(SpeedTestService.OfficialDownloadUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Ookla indirme sayfası açılamadı: {exception}");
        }
    }

    private void PostToUi(Action action) =>
        _uiContext.Post(
            static state => ((Action)state!).Invoke(),
            action);

    private static void ReplaceItems<T>(
        ObservableCollection<T> destination,
        IEnumerable<T> source)
    {
        destination.Clear();
        foreach (T item in source)
        {
            destination.Add(item);
        }
    }
}
