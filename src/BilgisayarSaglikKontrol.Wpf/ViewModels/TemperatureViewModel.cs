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

public sealed class TemperatureViewModel : AsyncActivatableViewModel
{
    private readonly ITemperatureSessionManager _sessionManager;
    private readonly ITemperatureUserInteractionService _interactionService;
    private readonly IProcessHeatImpactService _processHeatImpactService;
    private readonly SynchronizationContext _uiContext;
    private readonly RelayCommand _startRecordingCommand;
    private readonly RelayCommand _stopCommand;
    private readonly RelayCommand _elevatedAccessCommand;
    private readonly RelayCommand _installPawnIoCommand;
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private Task _commandTask = Task.CompletedTask;
    private Task _deactivationTask = Task.CompletedTask;
    private Task _processImpactTask = Task.CompletedTask;
    private DateTimeOffset _lastProcessImpactAt;
    private double? _cpuTemperature;
    private double? _gpuTemperature;
    private string? _cpuName;
    private string? _gpuName;
    private string? _cpuStatus;
    private string? _gpuStatus;
    private string? _cpuMaximum;
    private string? _gpuMaximum;
    private string? _cpuFanSpeed;
    private string? _gpuFanSpeed;
    private string? _cpuClockSpeed;
    private string? _gpuClockSpeed;
    private string? _cpuUsage;
    private double _cpuUsageValue;
    private string? _gpuUsage;
    private string? _statusMessage;
    private string? _errorMessage;
    private string? _reportPath;
    private string? _cpuSource;
    private string? _gpuSource;
    private int _sampleCount;
    private bool _isBusy;
    private bool _isMonitoring;
    private bool _isRecording;
    private bool _pawnIoInstallRecommended;
    private bool _elevationRecommended;
    private bool _isElevatedSensorSource;
    private Brush _cpuAccentBrush;
    private Brush _gpuAccentBrush;

    public TemperatureViewModel(
        ITemperatureSessionManager sessionManager,
        ITemperatureUserInteractionService interactionService,
        IProcessHeatImpactService? processHeatImpactService = null)
    {
        _sessionManager = sessionManager
            ?? throw new ArgumentNullException(nameof(sessionManager));
        _interactionService = interactionService
            ?? throw new ArgumentNullException(nameof(interactionService));
        _processHeatImpactService = processHeatImpactService ?? new ProcessHeatImpactService();
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _cpuAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _gpuAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _startRecordingCommand = new RelayCommand(
            _ => StartTrackedCommand(StartRecordingAsync),
            _ => !IsBusy && !IsRecording);
        _stopCommand = new RelayCommand(
            _ => StartTrackedCommand(StopMonitoringAsync),
            _ => !IsBusy && IsMonitoring);
        _elevatedAccessCommand = new RelayCommand(
            _ => StartTrackedCommand(UseElevatedAccessAsync),
            _ => !IsBusy && ElevationRecommended && !IsRecording);
        _installPawnIoCommand = new RelayCommand(
            _ => StartTrackedCommand(InstallPawnIoAsync),
            _ => !IsBusy && PawnIoInstallRecommended && !IsRecording);
        OpenReportsCommand = new RelayCommand(
            _ => _interactionService.OpenReportsFolder());
        _sessionManager.Updated += OnSessionUpdated;
        ApplySnapshot(_sessionManager.Current);
    }

    public double? CpuTemperature
    {
        get => _cpuTemperature;
        private set => SetProperty(ref _cpuTemperature, value);
    }

    public double? GpuTemperature
    {
        get => _gpuTemperature;
        private set => SetProperty(ref _gpuTemperature, value);
    }

    public string? CpuName
    {
        get => _cpuName;
        private set => SetProperty(ref _cpuName, value);
    }

    public string? GpuName
    {
        get => _gpuName;
        private set => SetProperty(ref _gpuName, value);
    }

    public string? CpuStatus
    {
        get => _cpuStatus;
        private set => SetProperty(ref _cpuStatus, value);
    }

    public string? GpuStatus
    {
        get => _gpuStatus;
        private set => SetProperty(ref _gpuStatus, value);
    }

    public string? CpuMaximum
    {
        get => _cpuMaximum;
        private set => SetProperty(ref _cpuMaximum, value);
    }

    public string? GpuMaximum
    {
        get => _gpuMaximum;
        private set => SetProperty(ref _gpuMaximum, value);
    }

    public string? CpuFanSpeed
    {
        get => _cpuFanSpeed;
        private set => SetProperty(ref _cpuFanSpeed, value);
    }

    public string? GpuFanSpeed
    {
        get => _gpuFanSpeed;
        private set => SetProperty(ref _gpuFanSpeed, value);
    }

    public string? CpuClockSpeed
    {
        get => _cpuClockSpeed;
        private set => SetProperty(ref _cpuClockSpeed, value);
    }

    public string? GpuClockSpeed
    {
        get => _gpuClockSpeed;
        private set => SetProperty(ref _gpuClockSpeed, value);
    }

    public string? CpuUsage
    {
        get => _cpuUsage;
        private set => SetProperty(ref _cpuUsage, value);
    }

    public double CpuUsageValue
    {
        get => _cpuUsageValue;
        private set => SetProperty(ref _cpuUsageValue, value);
    }

    public string? GpuUsage
    {
        get => _gpuUsage;
        private set => SetProperty(ref _gpuUsage, value);
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public string? ReportPath
    {
        get => _reportPath;
        private set => SetProperty(ref _reportPath, value);
    }

    public string? CpuSource
    {
        get => _cpuSource;
        private set => SetProperty(ref _cpuSource, value);
    }

    public string? GpuSource
    {
        get => _gpuSource;
        private set => SetProperty(ref _gpuSource, value);
    }

    public int SampleCount
    {
        get => _sampleCount;
        private set => SetProperty(ref _sampleCount, value);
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

    public bool IsMonitoring
    {
        get => _isMonitoring;
        private set
        {
            if (SetProperty(ref _isMonitoring, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool IsRecording
    {
        get => _isRecording;
        private set
        {
            if (SetProperty(ref _isRecording, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool PawnIoInstallRecommended
    {
        get => _pawnIoInstallRecommended;
        private set
        {
            if (SetProperty(ref _pawnIoInstallRecommended, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool ElevationRecommended
    {
        get => _elevationRecommended;
        private set
        {
            if (SetProperty(ref _elevationRecommended, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool IsElevatedSensorSource
    {
        get => _isElevatedSensorSource;
        private set => SetProperty(ref _isElevatedSensorSource, value);
    }

    public Brush CpuAccentBrush
    {
        get => _cpuAccentBrush;
        private set => SetProperty(ref _cpuAccentBrush, value);
    }

    public Brush GpuAccentBrush
    {
        get => _gpuAccentBrush;
        private set => SetProperty(ref _gpuAccentBrush, value);
    }

    public ICommand StartRecordingCommand => _startRecordingCommand;
    public ICommand StopCommand => _stopCommand;
    public ICommand ElevatedAccessCommand => _elevatedAccessCommand;
    public ICommand InstallPawnIoCommand => _installPawnIoCommand;
    public ICommand OpenReportsCommand { get; }
    public ObservableCollection<ChartPointViewModel> TemperatureHistory { get; } = [];
    public ObservableCollection<ProcessHeatImpactViewModel> ProcessHeatImpacts { get; } = [];

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        PostToUi(() => IsBusy = true);
        try
        {
            await ObserveTaskAsync(_deactivationTask).ConfigureAwait(false);
            await _sessionManager.StartPreviewAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            PostToUi(() => IsBusy = false);
        }
    }

    protected override void OnDeactivating()
    {
        if (!_sessionManager.Current.IsRecording)
        {
            _deactivationTask = _sessionManager.StopPreviewAsync();
        }
    }

    protected override async ValueTask OnDisposedAsync()
    {
        _lifetimeCancellation.Cancel();
        await ObserveTaskAsync(_commandTask).ConfigureAwait(false);
        await ObserveTaskAsync(_deactivationTask).ConfigureAwait(false);
        _sessionManager.Updated -= OnSessionUpdated;
        await _sessionManager.DisposeAsync().ConfigureAwait(false);
        _lifetimeCancellation.Dispose();
    }

    protected override void OnActivationFailed(Exception exception)
    {
        Trace.TraceError($"Sıcaklık ekranı hazırlanamadı: {exception}");
        PostToUi(() =>
        {
            IsBusy = false;
            ErrorMessage = "Sıcaklık bilgileri yüklenemedi.";
        });
    }

    private async Task StartRecordingAsync()
    {
        await ExecuteBusyAsync(
                () => _sessionManager.StartRecordingAsync(
                    _lifetimeCancellation.Token),
                "Sıcaklık kayıt oturumu başlatılamadı.")
            .ConfigureAwait(false);
    }

    private async Task StopMonitoringAsync()
    {
        await ExecuteBusyAsync(
                () => _sessionManager.StopAsync(
                    "Sıcaklık izlemesi kullanıcı tarafından durduruldu.",
                    _lifetimeCancellation.Token),
                "Sıcaklık izlemesi durdurulamadı.")
            .ConfigureAwait(false);
    }

    private async Task UseElevatedAccessAsync()
    {
        if (!_interactionService.ConfirmElevatedSensorAccess())
        {
            return;
        }

        await ExecuteBusyAsync(
                () => _sessionManager.UseElevatedSensorSourceAsync(
                    _lifetimeCancellation.Token),
                "Yönetici izinli sıcaklık sensörü açılamadı.")
            .ConfigureAwait(false);
    }

    private async Task InstallPawnIoAsync()
    {
        if (!_interactionService.ConfirmPawnIoInstallation())
        {
            return;
        }

        var progress = new Progress<string>(message => StatusMessage = message);
        bool succeeded = await ExecuteBusyAsync(
                () => _sessionManager.InstallPawnIoAsync(
                    progress,
                    _lifetimeCancellation.Token),
                "PawnIO sensör sürücüsü kurulamadı.")
            .ConfigureAwait(false);
        if (succeeded)
        {
            PostToUi(() => _interactionService.ShowInformation(
                "PawnIO sensör sürücüsü kuruldu. Yeni sürücünün yüklenmesi için uygulamayı yeniden başlatın.",
                "Kurulum Tamamlandı"));
        }
    }

    private async Task<bool> ExecuteBusyAsync(
        Func<Task> operation,
        string fallbackError)
    {
        PostToUi(() => IsBusy = true);
        try
        {
            await operation().ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException exception)
        {
            PostToUi(() => StatusMessage = string.IsNullOrWhiteSpace(exception.Message)
                ? "İşlem iptal edildi."
                : exception.Message);
            return false;
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Sıcaklık işlemi başarısız oldu: {exception}");
            PostToUi(() =>
            {
                ErrorMessage = fallbackError;
                _interactionService.ShowError(fallbackError);
            });
            return false;
        }
        finally
        {
            PostToUi(() => IsBusy = false);
        }
    }

    private void StartTrackedCommand(Func<Task> operation)
    {
        if (_commandTask.IsCompleted)
        {
            _commandTask = operation();
        }
    }

    private void OnSessionUpdated(
        object? sender,
        TemperatureSessionUpdatedEventArgs eventArgs) =>
        PostToUi(() => ApplySnapshot(eventArgs.Snapshot));

    private void ApplySnapshot(TemperatureSessionSnapshot update)
    {
        global::BilgisayarSaglikKontrol.TemperatureSnapshot? sensor =
            update.SensorSnapshot;
        CpuTemperature = Round(sensor?.CpuCelsius);
        GpuTemperature = Round(sensor?.GpuCelsius);
        CpuName = EmptyToNull(sensor?.CpuHardware);
        GpuName = EmptyToNull(sensor?.GpuHardware);
        TemperatureState cpuState = TemperatureThresholdPolicy.EvaluateCpu(
            CpuTemperature);
        TemperatureState gpuState = TemperatureThresholdPolicy.EvaluateGpu(
            GpuTemperature);
        CpuStatus = cpuState.StatusText;
        GpuStatus = gpuState.StatusText;
        CpuAccentBrush = ResolveSeverityBrush(cpuState.Severity);
        GpuAccentBrush = ResolveSeverityBrush(gpuState.Severity);
        CpuMaximum = FormatTemperature(update.CpuStatistics.Maximum);
        GpuMaximum = FormatTemperature(update.GpuStatistics.Maximum);
        CpuFanSpeed = FormatMetric(sensor?.CpuFanRpm, "RPM", 0);
        GpuFanSpeed = FormatMetric(sensor?.GpuFanRpm, "RPM", 0);
        CpuClockSpeed = FormatMetric(sensor?.CpuClockMhz, "MHz", 0);
        GpuClockSpeed = FormatMetric(sensor?.GpuClockMhz, "MHz", 0);
        CpuUsage = FormatMetric(update.CpuUsagePercent, "%", 1);
        CpuUsageValue = Math.Clamp(update.CpuUsagePercent ?? 0, 0, 100);
        GpuUsage = FormatMetric(sensor?.GpuUsagePercent, "%", 1);
        CpuSource = EmptyToNull(sensor?.CpuTemperatureSource);
        GpuSource = EmptyToNull(sensor?.GpuTemperatureSource);
        StatusMessage = update.StatusMessage;
        ErrorMessage = update.ErrorMessage;
        ReportPath = update.CsvReportPath;
        SampleCount = update.SampleCount;
        IsMonitoring = update.IsRunning;
        IsRecording = update.IsRecording;
        PawnIoInstallRecommended = update.PawnIoInstallRecommended;
        ElevationRecommended = update.ElevationRecommended;
        IsElevatedSensorSource = update.IsElevatedSensorSource;
        StartProcessImpactRefresh();

        ReplaceItems(
            TemperatureHistory,
            update.History.Select(sample => new ChartPointViewModel
            {
                Timestamp = sample.Timestamp,
                PrimaryValue = sample.CpuUsagePercent,
                SecondaryValue = null
            }));
        RaiseCommandStates();
    }

    private void StartProcessImpactRefresh()
    {
        if (!_processImpactTask.IsCompleted || DateTimeOffset.UtcNow - _lastProcessImpactAt < TimeSpan.FromSeconds(2)) return;
        _lastProcessImpactAt = DateTimeOffset.UtcNow;
        _processImpactTask = RefreshProcessImpactsAsync();
    }

    private async Task RefreshProcessImpactsAsync()
    {
        try
        {
            IReadOnlyList<ProcessHeatImpact> items = await _processHeatImpactService.GetTopImpactsAsync(_lifetimeCancellation.Token).ConfigureAwait(false);
            PostToUi(() => ReplaceItems(ProcessHeatImpacts, items.Select(item => new ProcessHeatImpactViewModel
            {
                Name = item.Name, CpuUsage = $"%{item.CpuPercent:0.0}", Impact = item.Impact
            })));
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Trace.TraceWarning($"İşlem ısı etkisi okunamadı: {exception.Message}"); }
    }

    private void RaiseCommandStates()
    {
        _startRecordingCommand.RaiseCanExecuteChanged();
        _stopCommand.RaiseCanExecuteChanged();
        _elevatedAccessCommand.RaiseCanExecuteChanged();
        _installPawnIoCommand.RaiseCanExecuteChanged();
    }

    private static double? Round(double? value) =>
        value.HasValue ? Math.Round(value.Value, 1) : null;

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static string? FormatTemperature(double? value) =>
        value.HasValue
            ? $"{value.Value.ToString("0.0", CultureInfo.CurrentCulture)} °C"
            : null;

    private static string? FormatMetric(
        double? value,
        string unit,
        int decimals)
    {
        if (!value.HasValue)
        {
            return null;
        }

        string format = decimals == 0 ? "0" : $"0.{new string('0', decimals)}";
        return $"{value.Value.ToString(format, CultureInfo.CurrentCulture)} {unit}";
    }

    private static Brush ResolveSeverityBrush(TemperatureSeverity severity) =>
        severity switch
        {
            TemperatureSeverity.Normal => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            TemperatureSeverity.Warning => ResolveBrush("WarningBrush", Brushes.Orange),
            TemperatureSeverity.High => ResolveBrush("HighBrush", Brushes.OrangeRed),
            TemperatureSeverity.Critical => ResolveBrush("CriticalBrush", Brushes.Red),
            _ => ResolveBrush("NeutralStatusBrush", Brushes.SlateGray)
        };

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private void PostToUi(Action action)
    {
        Dispatcher dispatcher = Application.Current?.Dispatcher ??
            Dispatcher.CurrentDispatcher;
        if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
        {
            return;
        }

        _uiContext.Post(
            static state => ((Action)state!).Invoke(),
            action);
    }

    private static async Task ObserveTaskAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Sayfa yaşam döngüsündeki beklenen iptal yolu.
        }
        catch
        {
            // Hata ilgili komut/oturum durumu üzerinden kullanıcıya iletilir.
        }
    }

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
