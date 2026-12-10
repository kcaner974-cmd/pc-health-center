using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class TemperatureSessionManager : ITemperatureSessionManager
{
    private static readonly TimeSpan SampleInterval = TimeSpan.FromSeconds(1);
    private const int HistoryCapacity = 60;

    private readonly ICpuPerformanceService _cpuPerformanceService;
    private readonly SemaphoreSlim _operationLock = new(1, 1);
    private readonly SemaphoreSlim _sampleLock = new(1, 1);
    private readonly Queue<TemperatureHistorySample> _history = new();
    private readonly TemperatureStatisticsAccumulator _cpuStatistics = new();
    private readonly TemperatureStatisticsAccumulator _gpuStatistics = new();
    private ITemperatureSensorSource _sensorSource = new LocalTemperatureSensorSource();
    private CancellationTokenSource? _loopCancellation;
    private Task _loopTask = Task.CompletedTask;
    private global::BilgisayarSaglikKontrol.TemperatureReportSession? _report;
    private global::BilgisayarSaglikKontrol.TemperatureSnapshot? _lastSensorSnapshot;
    private double? _lastCpuUsage;
    private DateTimeOffset? _sessionStartedAt;
    private string? _cpuSource;
    private string? _gpuSource;
    private string? _csvReportPath;
    private string? _summaryReportPath;
    private int _sampleCount;
    private volatile bool _isMonitoring;
    private volatile bool _isRecording;
    private bool _disposed;

    public TemperatureSessionManager(ICpuPerformanceService cpuPerformanceService)
    {
        _cpuPerformanceService = cpuPerformanceService
            ?? throw new ArgumentNullException(nameof(cpuPerformanceService));
        Current = CreateSnapshot(
            TemperatureSessionState.Stopped,
            "Sıcaklık izlemesi kapalı.",
            null);
    }

    public event EventHandler<TemperatureSessionUpdatedEventArgs>? Updated;

    public TemperatureSessionSnapshot Current { get; private set; }

    public async Task StartPreviewAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_isMonitoring)
            {
                await StartMonitoringCoreAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task StartRecordingAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_isRecording)
            {
                return;
            }

            if (!_isMonitoring)
            {
                await StartMonitoringCoreAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
            if (!_isMonitoring || _lastSensorSnapshot is null)
            {
                throw new InvalidOperationException(
                    "Kayıt başlatmak için kullanılabilir CPU veya GPU sıcaklık sensörü bulunamadı.");
            }

            await _sampleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                _report = await global::BilgisayarSaglikKontrol
                    .TemperatureReportSession.CreateAsync(cancellationToken)
                    .ConfigureAwait(false);
                _csvReportPath = _report.CsvPath;
                _summaryReportPath = _report.SummaryPath;
                _cpuStatistics.Reset();
                _gpuStatistics.Reset();
                _history.Clear();
                _sampleCount = 0;
                _sessionStartedAt = DateTimeOffset.Now;
                _cpuSource = null;
                _gpuSource = null;
                _isRecording = true;

                TemperatureSampleResult firstRecordingSample =
                    await CaptureSampleAsync(cancellationToken)
                        .ConfigureAwait(false);
                await RecordSampleCoreAsync(
                        firstRecordingSample,
                        appendReport: true,
                        cancellationToken)
                    .ConfigureAwait(false);
                Publish(
                    TemperatureSessionState.Recording,
                    "Sıcaklık kayıt oturumu çalışıyor.",
                    null);
            }
            catch
            {
                if (_report is not null)
                {
                    await _report.DisposeAsync().ConfigureAwait(false);
                    _report = null;
                }
                _isRecording = false;
                throw;
            }
            finally
            {
                _sampleLock.Release();
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task StopAsync(
        string reason,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await StopCoreAsync(reason).ConfigureAwait(false);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task StopPreviewAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_isMonitoring && !_isRecording)
            {
                await StopCoreAsync(
                        "Sayfadan ayrıldığı için canlı önizleme durduruldu.")
                    .ConfigureAwait(false);
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task UseElevatedSensorSourceAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_isRecording)
            {
                throw new InvalidOperationException(
                    "Yönetici izinli sensöre geçmeden önce aktif kayıt oturumunu durdurun.");
            }

            bool restartPreview = _isMonitoring;
            if (_isMonitoring)
            {
                await StopCoreAsync("Sensör erişim yöntemi değiştiriliyor...")
                    .ConfigureAwait(false);
            }

            ITemperatureSensorSource previousSource = _sensorSource;
            ElevatedTemperatureSensorSource elevatedSource;
            try
            {
                elevatedSource = await ElevatedTemperatureSensorSource
                    .CreateAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                if (restartPreview)
                {
                    await StartMonitoringCoreAsync(CancellationToken.None)
                        .ConfigureAwait(false);
                }
                throw;
            }

            _sensorSource = elevatedSource;
            await previousSource.DisposeAsync().ConfigureAwait(false);
            await StartMonitoringCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async Task InstallPawnIoAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_isMonitoring)
            {
                await StopCoreAsync(
                        "PawnIO kurulumu için sıcaklık izlemesi durduruldu.")
                    .ConfigureAwait(false);
            }

            await global::BilgisayarSaglikKontrol.CpuSensorDriverInstaller
                .InstallAsync(progress, cancellationToken)
                .ConfigureAwait(false);
            Publish(
                TemperatureSessionState.Stopped,
                "PawnIO kuruldu. Sensör sürücüsünü kullanmak için uygulamayı yeniden başlatın.",
                null);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        await _operationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            await StopCoreAsync("Uygulama kapatıldığı için sıcaklık izlemesi durduruldu.")
                .ConfigureAwait(false);
            await _sensorSource.DisposeAsync().ConfigureAwait(false);
            _disposed = true;
        }
        finally
        {
            _operationLock.Release();
            _operationLock.Dispose();
            _sampleLock.Dispose();
        }
    }

    private async Task StartMonitoringCoreAsync(CancellationToken cancellationToken)
    {
        Publish(
            TemperatureSessionState.Starting,
            "CPU ve GPU sensörleri hazırlanıyor...",
            null);

        try
        {
            await _sensorSource.OpenAsync(cancellationToken).ConfigureAwait(false);
            TemperatureSampleResult first = await CaptureSampleAsync(cancellationToken)
                .ConfigureAwait(false);

            _cpuStatistics.Reset();
            _gpuStatistics.Reset();
            _history.Clear();
            _sampleCount = 0;
            _sessionStartedAt = DateTimeOffset.Now;
            _cpuSource = null;
            _gpuSource = null;
            _isMonitoring = true;
            await RecordSampleCoreAsync(
                    first,
                    appendReport: false,
                    cancellationToken)
                .ConfigureAwait(false);

            bool hasTemperature = first.SensorSnapshot.CpuCelsius.HasValue ||
                                  first.SensorSnapshot.GpuCelsius.HasValue;
            if (!hasTemperature)
            {
                _isMonitoring = false;
                await _sensorSource.CloseAsync(CancellationToken.None)
                    .ConfigureAwait(false);
                Publish(
                    TemperatureSessionState.Unavailable,
                    "CPU veya GPU sıcaklık sensörü bulunamadı.",
                    first.ErrorMessage);
                return;
            }

            Publish(
                TemperatureSessionState.Previewing,
                _sensorSource.IsElevated && first.SensorSnapshot.CpuCelsius.HasValue
                    ? "CPU sıcaklık erişimi etkin."
                    : "Canlı sıcaklık önizlemesi çalışıyor.",
                first.ErrorMessage);
            _loopCancellation = new CancellationTokenSource();
            CancellationToken loopToken = _loopCancellation.Token;
            _loopTask = Task.Run(
                () => RunSamplingLoopAsync(loopToken),
                CancellationToken.None);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await SafeCloseSourceAsync().ConfigureAwait(false);
            Publish(
                TemperatureSessionState.Stopped,
                "Sıcaklık sensörü başlatma işlemi iptal edildi.",
                null);
            throw;
        }
        catch (Exception exception)
        {
            await SafeCloseSourceAsync().ConfigureAwait(false);
            _isMonitoring = false;
            Trace.TraceError($"Sıcaklık sensörleri başlatılamadı: {exception}");
            Publish(
                TemperatureSessionState.Faulted,
                "Sıcaklık sensörleri başlatılamadı.",
                exception.Message);
        }
    }

    private async Task RunSamplingLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(SampleInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken)
                       .ConfigureAwait(false))
            {
                await _sampleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    if (!_isMonitoring)
                    {
                        break;
                    }

                    try
                    {
                        TemperatureSampleResult sample = await CaptureSampleAsync(
                                cancellationToken)
                            .ConfigureAwait(false);
                        await RecordSampleCoreAsync(
                                sample,
                                _isRecording,
                                cancellationToken)
                            .ConfigureAwait(false);
                        Publish(
                            _isRecording
                                ? TemperatureSessionState.Recording
                                : TemperatureSessionState.Previewing,
                            _isRecording
                                ? "Sıcaklık kayıt oturumu çalışıyor."
                                : _sensorSource.IsElevated &&
                                  sample.SensorSnapshot.CpuCelsius.HasValue
                                    ? "CPU sıcaklık erişimi etkin."
                                    : "Canlı sıcaklık önizlemesi çalışıyor.",
                            sample.ErrorMessage);
                    }
                    catch (OperationCanceledException) when (
                        cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        Trace.TraceError($"Sıcaklık örneği kaydedilemedi: {exception}");
                        if (_report is not null)
                        {
                            await _report.DisposeAsync().ConfigureAwait(false);
                            _report = null;
                            _isRecording = false;
                        }
                        Publish(
                            TemperatureSessionState.Previewing,
                            "Son sıcaklık örneği kaydedilemedi; canlı izleme devam ediyor.",
                            exception.Message);
                    }
                }
                finally
                {
                    _sampleLock.Release();
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // İzleme durdurulurken beklenen kapanış yolu.
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Sıcaklık örnekleme döngüsü hatası: {exception}");
            _isMonitoring = false;
            _isRecording = false;
            if (_report is not null)
            {
                try
                {
                    await _report.CompleteAsync(BuildSummary(), CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // Asıl örnekleme hatası aşağıdaki durumla raporlanır.
                }
                await _report.DisposeAsync().ConfigureAwait(false);
                _report = null;
            }
            await SafeCloseSourceAsync().ConfigureAwait(false);
            Publish(
                TemperatureSessionState.Faulted,
                "Sıcaklık örnekleme döngüsü durdu.",
                exception.Message);
        }
    }

    private async Task<TemperatureSampleResult> CaptureSampleAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task<global::BilgisayarSaglikKontrol.TemperatureSnapshot> sensorTask =
            _sensorSource.ReadAsync(cancellationToken);
        Task<double?> cpuUsageTask = ReadCpuUsageSafelyAsync(cancellationToken);

        global::BilgisayarSaglikKontrol.TemperatureSnapshot sensorSnapshot;
        string? sensorError = null;
        try
        {
            sensorSnapshot = await sensorTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            sensorError = exception.Message;
            sensorSnapshot = CreateUnavailableSensorSnapshot();
        }

        double? cpuUsage = await cpuUsageTask.ConfigureAwait(false);
        return new TemperatureSampleResult(sensorSnapshot, cpuUsage, sensorError);
    }

    private async Task<double?> ReadCpuUsageSafelyAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            return await _cpuPerformanceService
                .GetUsagePercentAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Trace.TraceWarning($"Sıcaklık ekranı CPU kullanımı okunamadı: {exception.Message}");
            return null;
        }
    }

    private async Task RecordSampleCoreAsync(
        TemperatureSampleResult sample,
        bool appendReport,
        CancellationToken cancellationToken)
    {
        _lastSensorSnapshot = sample.SensorSnapshot;
        _lastCpuUsage = sample.CpuUsagePercent;
        _cpuStatistics.Add(sample.SensorSnapshot.CpuCelsius);
        _gpuStatistics.Add(sample.SensorSnapshot.GpuCelsius);
        if (sample.SensorSnapshot.CpuCelsius.HasValue &&
            !string.IsNullOrWhiteSpace(sample.SensorSnapshot.CpuTemperatureSource))
        {
            _cpuSource = sample.SensorSnapshot.CpuTemperatureSource;
        }
        if (sample.SensorSnapshot.GpuCelsius.HasValue &&
            !string.IsNullOrWhiteSpace(sample.SensorSnapshot.GpuTemperatureSource))
        {
            _gpuSource = sample.SensorSnapshot.GpuTemperatureSource;
        }

        _sampleCount++;
        _history.Enqueue(new TemperatureHistorySample(
            sample.SensorSnapshot.Timestamp,
            sample.SensorSnapshot.CpuCelsius,
            sample.SensorSnapshot.GpuCelsius,
            sample.CpuUsagePercent));
        while (_history.Count > HistoryCapacity)
        {
            _history.Dequeue();
        }

        if (appendReport && _report is not null)
        {
            await _report.AppendAsync(sample.SensorSnapshot, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task StopCoreAsync(string reason)
    {
        if (!_isMonitoring && !_isRecording && _report is null)
        {
            return;
        }

        Publish(TemperatureSessionState.Stopping, "Sıcaklık izlemesi durduruluyor...", null);
        _isMonitoring = false;
        _loopCancellation?.Cancel();
        try
        {
            await _loopTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Örnekleme döngüsü durduruldu.
        }

        string? reportError = null;
        if (_report is not null)
        {
            try
            {
                await _report.CompleteAsync(BuildSummary(), CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                reportError = exception.Message;
            }
            finally
            {
                await _report.DisposeAsync().ConfigureAwait(false);
                _report = null;
            }
        }

        await SafeCloseSourceAsync().ConfigureAwait(false);
        _loopCancellation?.Dispose();
        _loopCancellation = null;
        _loopTask = Task.CompletedTask;
        _isRecording = false;
        Publish(
            TemperatureSessionState.Stopped,
            reason,
            reportError);
    }

    private async Task SafeCloseSourceAsync()
    {
        try
        {
            await _sensorSource.CloseAsync(CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning($"Sıcaklık sensörü kapatılamadı: {exception.Message}");
        }
    }

    private void Publish(
        TemperatureSessionState state,
        string? statusMessage,
        string? errorMessage)
    {
        Current = CreateSnapshot(state, statusMessage, errorMessage);
        Updated?.Invoke(this, new TemperatureSessionUpdatedEventArgs(Current));
    }

    private TemperatureSessionSnapshot CreateSnapshot(
        TemperatureSessionState state,
        string? statusMessage,
        string? errorMessage)
    {
        bool cpuMissing = !(_lastSensorSnapshot?.CpuCelsius.HasValue ?? false);
        bool driverInstalled = _lastSensorSnapshot?.CpuSensorDriverInstalled ??
            global::BilgisayarSaglikKontrol.TemperatureMonitorService
                .IsCpuSensorDriverInstalled;
        return new TemperatureSessionSnapshot(
            state,
            _lastSensorSnapshot,
            _lastCpuUsage,
            _cpuStatistics.Snapshot,
            _gpuStatistics.Snapshot,
            _sampleCount,
            _sessionStartedAt,
            statusMessage,
            errorMessage,
            _sensorSource.IsElevated,
            cpuMissing && !driverInstalled,
            cpuMissing && !_sensorSource.IsElevated && !IsAdministrator(),
            _csvReportPath,
            _summaryReportPath,
            _history.ToArray());
    }

    private global::BilgisayarSaglikKontrol.TemperatureSnapshot
        CreateUnavailableSensorSnapshot() =>
        new(
            DateTimeOffset.Now,
            null,
            null,
            _lastSensorSnapshot?.CpuHardware ?? string.Empty,
            _lastSensorSnapshot?.GpuHardware ?? string.Empty,
            string.Empty,
            string.Empty,
            global::BilgisayarSaglikKontrol.TemperatureMonitorService
                .IsCpuSensorDriverInstalled,
            global::BilgisayarSaglikKontrol.TemperatureMonitorService
                .CpuSensorDriverVersion);

    private string BuildSummary()
    {
        DateTimeOffset finishedAt = DateTimeOffset.Now;
        DateTimeOffset startedAt = _sessionStartedAt ?? finishedAt;
        return string.Join(
            Environment.NewLine,
            "SICAKLIK TAKİBİ ÖZETİ",
            $"Başlangıç: {startedAt:dd.MM.yyyy HH:mm:ss}",
            $"Bitiş: {finishedAt:dd.MM.yyyy HH:mm:ss}",
            $"Toplam süre: {FormatDuration(finishedAt - startedAt)}",
            $"Ölçüm sayısı: {_sampleCount}",
            "",
            $"CPU başlangıç: {FormatTemperature(_cpuStatistics.Start)}",
            $"CPU veri kaynağı: {FormatSource(_cpuSource)}",
            $"CPU en yüksek: {FormatTemperature(_cpuStatistics.Maximum)}",
            $"CPU ortalama: {FormatTemperature(_cpuStatistics.Average)}",
            $"CPU zirve artışı: {FormatTemperature(_cpuStatistics.PeakIncrease)}",
            "",
            $"GPU başlangıç: {FormatTemperature(_gpuStatistics.Start)}",
            $"GPU veri kaynağı: {FormatSource(_gpuSource)}",
            $"GPU en yüksek: {FormatTemperature(_gpuStatistics.Maximum)}",
            $"GPU ortalama: {FormatTemperature(_gpuStatistics.Average)}",
            $"GPU zirve artışı: {FormatTemperature(_gpuStatistics.PeakIncrease)}");
    }

    private static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity)
            .IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static string FormatTemperature(double? value) =>
        value.HasValue
            ? $"{value.Value.ToString("0.0", CultureInfo.InvariantCulture)} °C"
            : "--";

    private static string FormatSource(string? source) =>
        string.IsNullOrWhiteSpace(source) ? "--" : source;

    private static string FormatDuration(TimeSpan value)
    {
        value = value < TimeSpan.Zero ? TimeSpan.Zero : value;
        return $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}";
    }

    private sealed record TemperatureSampleResult(
        global::BilgisayarSaglikKontrol.TemperatureSnapshot SensorSnapshot,
        double? CpuUsagePercent,
        string? ErrorMessage);

    private sealed class TemperatureStatisticsAccumulator
    {
        public double? Start { get; private set; }
        public double? Current { get; private set; }
        public double? Minimum { get; private set; }
        public double? Maximum { get; private set; }
        public double Sum { get; private set; }
        public int Count { get; private set; }
        public double? Average => Count == 0 ? null : Sum / Count;
        public double? PeakIncrease => Start.HasValue && Maximum.HasValue
            ? Maximum.Value - Start.Value
            : null;

        public TemperatureStatisticsSnapshot Snapshot => new(
            Start,
            Current,
            Minimum,
            Maximum,
            Average,
            Count);

        public void Add(double? value)
        {
            if (!value.HasValue)
            {
                return;
            }

            Start ??= value.Value;
            Current = value.Value;
            Minimum = !Minimum.HasValue || value.Value < Minimum.Value
                ? value.Value
                : Minimum;
            Maximum = !Maximum.HasValue || value.Value > Maximum.Value
                ? value.Value
                : Maximum;
            Sum += value.Value;
            Count++;
        }

        public void Reset()
        {
            Start = null;
            Current = null;
            Minimum = null;
            Maximum = null;
            Sum = 0;
            Count = 0;
        }
    }
}
