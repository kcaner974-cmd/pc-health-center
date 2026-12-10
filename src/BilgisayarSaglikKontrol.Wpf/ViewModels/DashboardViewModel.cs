using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class DashboardViewModel : ViewModelBase, IActivatableViewModel, IAsyncDisposable
{
    private static readonly TimeSpan LiveRefreshInterval = TimeSpan.FromSeconds(1);
    private readonly IDashboardService _dashboardService;
    private readonly IDashboardHistoryService _historyService;
    private readonly IDiagnosticEngine _diagnosticEngine;
    private readonly ISystemHealthService _systemHealthService;
    private readonly RelayCommand _showHealthComponentsCommand;
    private readonly RelayCommand _showActiveFindingsCommand;
    private readonly SynchronizationContext _uiContext;
    private readonly object _lifecycleLock = new();
    private CancellationTokenSource? _refreshCancellation;
    private Task _refreshTask = Task.CompletedTask;
    private bool _disposed;
    private double? _cpuUsage;
    private double? _memoryUsage;
    private double? _diskUsage;
    private double? _diskActivity;
    private double? _systemHealth;
    private string _cpuStatus = "--";
    private string _memoryStatus = "--";
    private string _diskStatus = "--";
    private Brush _cpuAccentBrush;
    private Brush _memoryAccentBrush;
    private Brush _diskAccentBrush;
    private Brush _systemHealthAccentBrush;
    private string _systemHealthStatus = "--";
    private string? _systemHealthDetail;
    private string? _healthExplanation;
    private string? _cpuModel;
    private string? _cpuCoreText;
    private string? _cpuFrequencyText;
    private string? _memoryUsageText;
    private string? _memoryUsedText;
    private string? _memoryAvailableText;
    private string? _diskUsageText;
    private string? _diskReadText;
    private string? _diskWriteText;
    private string? _diskActivityText;
    private string? _computerName;
    private string? _userName;
    private string? _operatingSystem;
    private string? _windowsVersion;
    private string? _totalMemory;
    private string? _lastBoot;
    private string? _uptime;
    private string? _internetStatus;
    private string? _ipAddress;
    private string? _dnsServer;
    private string? _dnsStatus;
    private string? _gatewayStatus;
    private string? _networkPing;
    private string? _lastSpeedTestDate;
    private string? _lastPing;
    private string? _lastDownload;
    private string? _lastUpload;
    private string? _speedTestStatus;
    private string? _updateStatus;
    private string? _securityStatus;
    private string? _cpuTemperature;
    private string? _gpuTemperature;
    private DateTimeOffset? _lastUpdatedAt;
    private int _activeFindingCount;
    private bool _hasActiveFindings;
    private string? _findingSignature;

    public DashboardViewModel(
        IDashboardService dashboardService,
        IDashboardHistoryService historyService,
        IDiagnosticEngine diagnosticEngine,
        ISystemHealthService systemHealthService)
    {
        _dashboardService = dashboardService ?? throw new ArgumentNullException(nameof(dashboardService));
        _historyService = historyService ?? throw new ArgumentNullException(nameof(historyService));
        _diagnosticEngine = diagnosticEngine ?? throw new ArgumentNullException(nameof(diagnosticEngine));
        _systemHealthService = systemHealthService ?? throw new ArgumentNullException(nameof(systemHealthService));
        _uiContext = SynchronizationContext.Current ??
            new DispatcherSynchronizationContext(Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _cpuAccentBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _memoryAccentBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _diskAccentBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _systemHealthAccentBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
        _showHealthComponentsCommand = new RelayCommand(_ => ShowHealthComponents());
        _showActiveFindingsCommand = new RelayCommand(_ => ShowActiveFindings());
    }

    public double? CpuUsage { get => _cpuUsage; private set => SetProperty(ref _cpuUsage, value); }
    public double? MemoryUsage { get => _memoryUsage; private set => SetProperty(ref _memoryUsage, value); }
    public double? DiskUsage { get => _diskUsage; private set => SetProperty(ref _diskUsage, value); }
    public double? DiskActivity { get => _diskActivity; private set => SetProperty(ref _diskActivity, value); }
    public double? SystemHealth { get => _systemHealth; private set => SetProperty(ref _systemHealth, value); }
    public string SystemHealthStatus { get => _systemHealthStatus; private set => SetProperty(ref _systemHealthStatus, value); }
    public string? SystemHealthDetail { get => _systemHealthDetail; private set => SetProperty(ref _systemHealthDetail, value); }
    public string? HealthExplanation { get => _healthExplanation; private set => SetProperty(ref _healthExplanation, value); }
    public string CpuStatus { get => _cpuStatus; private set => SetProperty(ref _cpuStatus, value); }
    public string MemoryStatus { get => _memoryStatus; private set => SetProperty(ref _memoryStatus, value); }
    public string DiskStatus { get => _diskStatus; private set => SetProperty(ref _diskStatus, value); }
    public Brush CpuAccentBrush { get => _cpuAccentBrush; private set => SetProperty(ref _cpuAccentBrush, value); }
    public Brush MemoryAccentBrush { get => _memoryAccentBrush; private set => SetProperty(ref _memoryAccentBrush, value); }
    public Brush DiskAccentBrush { get => _diskAccentBrush; private set => SetProperty(ref _diskAccentBrush, value); }
    public Brush SystemHealthAccentBrush { get => _systemHealthAccentBrush; private set => SetProperty(ref _systemHealthAccentBrush, value); }
    public string? CpuModel { get => _cpuModel; private set => SetProperty(ref _cpuModel, value); }
    public string? CpuCoreText { get => _cpuCoreText; private set => SetProperty(ref _cpuCoreText, value); }
    public string? CpuFrequencyText { get => _cpuFrequencyText; private set => SetProperty(ref _cpuFrequencyText, value); }
    public string? MemoryUsageText { get => _memoryUsageText; private set => SetProperty(ref _memoryUsageText, value); }
    public string? MemoryUsedText { get => _memoryUsedText; private set => SetProperty(ref _memoryUsedText, value); }
    public string? MemoryAvailableText { get => _memoryAvailableText; private set => SetProperty(ref _memoryAvailableText, value); }
    public string? DiskUsageText { get => _diskUsageText; private set => SetProperty(ref _diskUsageText, value); }
    public string? DiskReadText { get => _diskReadText; private set => SetProperty(ref _diskReadText, value); }
    public string? DiskWriteText { get => _diskWriteText; private set => SetProperty(ref _diskWriteText, value); }
    public string? DiskActivityText { get => _diskActivityText; private set => SetProperty(ref _diskActivityText, value); }
    public string? ComputerName { get => _computerName; private set => SetProperty(ref _computerName, value); }
    public string? UserName { get => _userName; private set => SetProperty(ref _userName, value); }
    public string? OperatingSystem { get => _operatingSystem; private set => SetProperty(ref _operatingSystem, value); }
    public string? WindowsVersion { get => _windowsVersion; private set => SetProperty(ref _windowsVersion, value); }
    public string? TotalMemory { get => _totalMemory; private set => SetProperty(ref _totalMemory, value); }
    public string? LastBoot { get => _lastBoot; private set => SetProperty(ref _lastBoot, value); }
    public string? Uptime { get => _uptime; private set => SetProperty(ref _uptime, value); }
    public string? InternetStatus { get => _internetStatus; private set => SetProperty(ref _internetStatus, value); }
    public string? IpAddress { get => _ipAddress; private set => SetProperty(ref _ipAddress, value); }
    public string? DnsServer { get => _dnsServer; private set => SetProperty(ref _dnsServer, value); }
    public string? DnsStatus { get => _dnsStatus; private set => SetProperty(ref _dnsStatus, value); }
    public string? GatewayStatus { get => _gatewayStatus; private set => SetProperty(ref _gatewayStatus, value); }
    public string? NetworkPing { get => _networkPing; private set => SetProperty(ref _networkPing, value); }
    public string? LastSpeedTestDate { get => _lastSpeedTestDate; private set => SetProperty(ref _lastSpeedTestDate, value); }
    public string? LastPing { get => _lastPing; private set => SetProperty(ref _lastPing, value); }
    public string? LastDownload { get => _lastDownload; private set => SetProperty(ref _lastDownload, value); }
    public string? LastUpload { get => _lastUpload; private set => SetProperty(ref _lastUpload, value); }
    public string? SpeedTestStatus { get => _speedTestStatus; private set => SetProperty(ref _speedTestStatus, value); }
    public string? UpdateStatus { get => _updateStatus; private set => SetProperty(ref _updateStatus, value); }
    public string? SecurityStatus { get => _securityStatus; private set => SetProperty(ref _securityStatus, value); }
    public string? CpuTemperature { get => _cpuTemperature; private set => SetProperty(ref _cpuTemperature, value); }
    public string? GpuTemperature { get => _gpuTemperature; private set => SetProperty(ref _gpuTemperature, value); }
    public DateTimeOffset? LastUpdatedAt { get => _lastUpdatedAt; private set => SetProperty(ref _lastUpdatedAt, value); }
    public int ActiveFindingCount { get => _activeFindingCount; private set => SetProperty(ref _activeFindingCount, value); }
    public bool HasActiveFindings { get => _hasActiveFindings; private set => SetProperty(ref _hasActiveFindings, value); }
    public ICommand ShowHealthComponentsCommand => _showHealthComponentsCommand;
    public ICommand ShowActiveFindingsCommand => _showActiveFindingsCommand;
    public ObservableCollection<DashboardMetricSample> StatusHistory { get; } = [];
    public ObservableCollection<DiagnosticFindingViewModel> ActiveFindings { get; } = [];

    public void Activate()
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_refreshCancellation is not null) return;
            _dashboardService.BeginSession();
            var cancellation = new CancellationTokenSource();
            Task previousTask = _refreshTask;
            _refreshCancellation = cancellation;
            _refreshTask = Task.Run(async () =>
            {
                try
                {
                    await ObservePreviousLoopAsync(previousTask).ConfigureAwait(false);
                    cancellation.Token.ThrowIfCancellationRequested();
                    await RunRefreshLoopAsync(cancellation.Token).ConfigureAwait(false);
                }
                finally { cancellation.Dispose(); }
            }, CancellationToken.None);
        }
    }

    public void Deactivate()
    {
        CancellationTokenSource? cancellation;
        lock (_lifecycleLock)
        {
            cancellation = _refreshCancellation;
            _refreshCancellation = null;
        }
        cancellation?.Cancel();
    }

    public async ValueTask DisposeAsync()
    {
        Task refreshTask;
        CancellationTokenSource? cancellation;
        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _disposed = true;
            cancellation = _refreshCancellation;
            _refreshCancellation = null;
            refreshTask = _refreshTask;
        }
        cancellation?.Cancel();
        await ObservePreviousLoopAsync(refreshTask).ConfigureAwait(false);
        await _diagnosticEngine.DisposeAsync().ConfigureAwait(false);
        if (_dashboardService is IDisposable disposableService) disposableService.Dispose();
    }

    private async Task RunRefreshLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(LiveRefreshInterval);
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                DashboardSnapshot snapshot = await _dashboardService.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
                var sample = new DashboardMetricSample(
                    snapshot.Timestamp,
                    snapshot.CpuUsagePercent,
                    snapshot.MemoryUsagePercent,
                    snapshot.DiskActivityPercent,
                    snapshot.CpuTemperatureCelsius,
                    snapshot.GpuTemperatureCelsius,
                    snapshot.TemperatureSampleTimestamp);
                DashboardHistoryUpdate historyUpdate = _historyService.Add(sample);
                var diagnosticContext = new DiagnosticContext(
                    snapshot,
                    _historyService.GetSnapshot(),
                    snapshot.Timestamp);
                IReadOnlyList<DiagnosticResult> findings = await _diagnosticEngine
                    .EvaluateAsync(diagnosticContext, cancellationToken)
                    .ConfigureAwait(false);
                SecurityEvaluation? securityEvaluation = snapshot.SecuritySnapshot is null
                    ? null
                    : SecurityStatusPolicy.Evaluate(snapshot.SecuritySnapshot);
                SystemHealthSnapshot health = _systemHealthService.Update(
                    findings,
                    securityEvaluation,
                    snapshot.Timestamp);
                _uiContext.Post(static state =>
                {
                    var update = (DashboardUpdate)state!;
                    if (!update.ViewModel._disposed)
                    {
                        update.ViewModel.ApplySnapshot(
                            update.Snapshot,
                            update.HistoryUpdate,
                            update.Findings,
                            update.Health);
                    }
                }, new DashboardUpdate(this, snapshot, historyUpdate, findings, health));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                string message = $"Dashboard yenileme döngüsü başarısız oldu: {exception}";
                Debug.WriteLine(message);
                Trace.TraceError(message);
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false)) break;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
        }
    }

    private void ApplySnapshot(
        DashboardSnapshot snapshot,
        DashboardHistoryUpdate historyUpdate,
        IReadOnlyList<DiagnosticResult> findings,
        SystemHealthSnapshot health)
    {
        CpuUsage = RoundPercentage(snapshot.CpuUsagePercent);
        MemoryUsage = RoundPercentage(snapshot.MemoryUsagePercent);
        DiskUsage = RoundPercentage(snapshot.SystemDiskUsagePercent);
        DiskActivity = RoundPercentage(snapshot.DiskActivityPercent);

        DashboardMetricState cpu = DashboardMetricStatusPolicy.EvaluateCpu(CpuUsage);
        DashboardMetricState memory = DashboardMetricStatusPolicy.EvaluateMemory(MemoryUsage);
        DashboardMetricState disk = DashboardMetricStatusPolicy.EvaluateDisk(DiskUsage);
        CpuStatus = cpu.StatusText;
        MemoryStatus = memory.StatusText;
        DiskStatus = disk.StatusText;
        CpuAccentBrush = ResolveMetricBrush(cpu.Severity);
        MemoryAccentBrush = ResolveMetricBrush(memory.Severity);
        DiskAccentBrush = ResolveMetricBrush(disk.Severity);

        CpuModel = snapshot.ProcessorModel;
        CpuCoreText = FormatCoreCounts(
            snapshot.PhysicalCoreCount,
            snapshot.LogicalProcessorCount);
        CpuFrequencyText = FormatFrequency(snapshot.CpuCurrentFrequencyMhz);
        MemoryUsageText = JoinCapacity(snapshot.MemoryUsedBytes, snapshot.MemoryTotalBytes);
        MemoryUsedText = FormatBytes(snapshot.MemoryUsedBytes);
        MemoryAvailableText = FormatBytes(snapshot.MemoryAvailableBytes);
        DiskUsageText = JoinCapacity(snapshot.SystemDiskUsedBytes, snapshot.SystemDiskTotalBytes);
        DiskReadText = FormatThroughput(snapshot.DiskReadBytesPerSecond);
        DiskWriteText = FormatThroughput(snapshot.DiskWriteBytesPerSecond);
        DiskActivityText = FormatMetric(DiskActivity, "%");
        ComputerName = snapshot.ComputerName;
        UserName = snapshot.UserName;
        OperatingSystem = snapshot.OperatingSystem;
        WindowsVersion = FormatWindowsVersion(snapshot.WindowsVersion, snapshot.WindowsBuild);
        TotalMemory = FormatBytes(snapshot.MemoryTotalBytes);
        LastBoot = snapshot.LastBootTime?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        Uptime = FormatUptime(snapshot.Uptime);
        InternetStatus = snapshot.NetworkAvailable == false
            ? "Bağdaştırıcı yok"
            : FormatCheckState(snapshot.InternetCheckState, "Bağlı", "Erişim yok");
        IpAddress = snapshot.LocalIpv4Address;
        DnsServer = snapshot.DnsServers.FirstOrDefault();
        DnsStatus = FormatCheckState(snapshot.DnsCheckState, "Çalışıyor", "Başarısız");
        GatewayStatus = FormatCheckState(snapshot.GatewayCheckState, "Erişilebilir", "Erişim yok");
        NetworkPing = FormatPing(snapshot.PingCheckState, snapshot.PingMilliseconds);
        LastSpeedTestDate = snapshot.LastSpeedTestDate?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        LastPing = FormatMetric(snapshot.SpeedTestPingMs, "ms");
        LastDownload = FormatMetric(snapshot.DownloadMbps, "Mbps");
        LastUpload = FormatMetric(snapshot.UploadMbps, "Mbps");
        SpeedTestStatus = snapshot.LastSpeedTestDate.HasValue ? null : "Henüz hız testi yapılmadı.";
        UpdateStatus = FormatUpdateStatus(snapshot.UpdateStatus, snapshot.PendingUpdateCount);
        SecurityStatus = FormatSecurityStatus(snapshot.SecurityStatus);
        CpuTemperature = FormatMetric(snapshot.CpuTemperatureCelsius, "°C");
        GpuTemperature = FormatMetric(snapshot.GpuTemperatureCelsius, "°C");
        LastUpdatedAt = snapshot.Timestamp;
        ApplyHealth(health);

        for (int index = 0; index < historyUpdate.RemovedSampleCount && StatusHistory.Count > 0; index++)
            StatusHistory.RemoveAt(0);
        StatusHistory.Add(historyUpdate.AddedSample);
        ApplyFindings(findings);
    }

    private void ApplyHealth(SystemHealthSnapshot health)
    {
        SystemHealth = health.Score;
        SystemHealthStatus = health.Status;
        SystemHealthDetail = health.ActiveFindingCount == 0
            ? "Aktif puan cezası yok"
            : $"{health.ActiveFindingCount} aktif bulgu";
        HealthExplanation = health.Explanation;
        SystemHealthAccentBrush = ResolveHealthBrush(
            health.SystemStatusResult.Level);
        ActiveFindingCount = health.ActiveFindingCount;
        HasActiveFindings = health.ActiveFindingCount > 0;
    }

    private void ApplyFindings(IReadOnlyList<DiagnosticResult> findings)
    {
        string signature = string.Join(
            '\u001F',
            findings.Select(finding =>
                $"{finding.Id}|{finding.Severity}|{finding.Title}|{finding.Description}|{finding.CurrentValue}|{finding.Recommendation.Text}|{finding.Recommendation.ActionTarget}|{LocalizedText.Translate(finding.Recommendation.ActionLabel ?? string.Empty)}|{finding.DetectedAt:O}"));
        if (string.Equals(_findingSignature, signature, StringComparison.Ordinal))
        {
            return;
        }

        _findingSignature = signature;
        ActiveFindings.Clear();
        foreach (DiagnosticResult finding in findings)
        {
            ActiveFindings.Add(new DiagnosticFindingViewModel(finding));
        }
    }

    private void ShowHealthComponents()
    {
        SystemHealthSnapshot? health = _systemHealthService.Current;
        string message = health is null
            ? "Sağlık değerlendirmesi henüz hazır değil."
            : $"Sistem durumu: {health.Status}\n{health.SystemStatusResult.Explanation}\n\n" +
              $"Performans: {health.PerformanceStatus}\n{health.PerformanceStatusResult.Explanation}\n\n" +
              $"Güvenlik: {health.SecurityStatus}\nWindows güvenlik durumuna göre değerlendirildi.";
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            "Sağlık Bileşenleri",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ShowActiveFindings()
    {
        SystemHealthSnapshot? health = _systemHealthService.Current;
        IReadOnlyList<DiagnosticResult>? findings = health?.ActiveFindings;
        if (findings is not { Count: > 0 })
        {
            MessageBox.Show(
                Application.Current?.MainWindow,
                LocalizedText.Translate("Şu anda aktif bir tanılama bulgusu yok."),
                LocalizedText.Translate("Aktif Sorunlar"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var message = new StringBuilder();
        foreach (DiagnosticResult finding in findings)
        {
            if (message.Length > 0) message.AppendLine().AppendLine();
            message.Append("• ").Append(LocalizedText.Translate(finding.Title))
                .Append(" (").Append(LocalizedText.Translate(FormatSeverity(finding.Severity))).AppendLine(")")
                .Append(LocalizedText.Translate(finding.Description));
            if (!string.IsNullOrWhiteSpace(finding.CurrentValue))
                message.AppendLine().AppendFormat(LocalizedText.Translate("Mevcut değer: {0}"), LocalizedText.Translate(finding.CurrentValue));
            if (!string.IsNullOrWhiteSpace(finding.Recommendation.Text))
                message.AppendLine().AppendFormat(LocalizedText.Translate("Öneri: {0}"), LocalizedText.Translate(finding.Recommendation.Text));
        }

        MessageBox.Show(
            Application.Current?.MainWindow,
            message.ToString(),
            LocalizedText.Translate("Aktif Sorunlar"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static string FormatSeverity(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "Bilgi",
        DiagnosticSeverity.Warning => "Dikkat",
        DiagnosticSeverity.High => "Yüksek",
        DiagnosticSeverity.Critical => "Kritik",
        _ => severity.ToString()
    };

    private static async Task ObservePreviousLoopAsync(Task task)
    {
        try { await task.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Trace.TraceError($"Önceki Dashboard döngüsü kapanamadı: {exception}"); }
    }

    private static double? RoundPercentage(double? value) =>
        value.HasValue ? Math.Round(Math.Clamp(value.Value, 0D, 100D), 1) : null;

    private static string? JoinCapacity(ulong? used, ulong? total) =>
        used.HasValue && total.HasValue ? $"{FormatBytes(used.Value)} / {FormatBytes(total.Value)}" : null;

    private static string? JoinCapacity(long? used, long? total) =>
        used >= 0 && total >= 0 ? $"{FormatBytes((ulong)used.Value)} / {FormatBytes((ulong)total.Value)}" : null;

    private static string FormatBytes(ulong bytes) =>
        string.Format(CultureInfo.CurrentCulture, "{0:N1} GB", bytes / 1_073_741_824D);

    private static string? FormatBytes(ulong? bytes) =>
        bytes.HasValue ? FormatBytes(bytes.Value) : null;

    private static string? FormatCoreCounts(
        uint? physicalCores,
        uint? logicalProcessors) =>
        physicalCores.HasValue || logicalProcessors.HasValue
            ? $"{physicalCores?.ToString(CultureInfo.CurrentCulture) ?? "--"} / {logicalProcessors?.ToString(CultureInfo.CurrentCulture) ?? "--"}"
            : null;

    private static string? FormatFrequency(double? frequencyMhz) =>
        frequencyMhz switch
        {
            >= 1000D => string.Format(
                CultureInfo.CurrentCulture,
                "{0:N2} GHz",
                frequencyMhz.Value / 1000D),
            > 0D => string.Format(
                CultureInfo.CurrentCulture,
                "{0:N0} MHz",
                frequencyMhz.Value),
            _ => null
        };

    private static string? FormatThroughput(double? bytesPerSecond) =>
        bytesPerSecond.HasValue
            ? string.Format(
                CultureInfo.CurrentCulture,
                "{0:N1} MB/s",
                Math.Max(0D, bytesPerSecond.Value) / 1_048_576D)
            : null;

    private static string? FormatUptime(TimeSpan? uptime)
    {
        if (!uptime.HasValue) return null;
        TimeSpan value = uptime.Value;
        return value.Days > 0
            ? $"{value.Days} gün {value.Hours} sa {value.Minutes} dk"
            : $"{value.Hours} sa {value.Minutes} dk";
    }

    private static string? FormatWindowsVersion(string? version, string? build)
    {
        string value = string.Join(
            " · ",
            new[]
            {
                string.IsNullOrWhiteSpace(version) ? null : version,
                string.IsNullOrWhiteSpace(build) ? null : $"Derleme {build}"
            }.Where(part => part is not null));
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string? FormatCheckState(NetworkCheckState? state, string success, string failure) => state switch
    {
        NetworkCheckState.Success => $"✓ {success}",
        NetworkCheckState.Failure => $"✕ {failure}",
        NetworkCheckState.Timeout => "⚠ Zaman aşımı",
        _ => null
    };

    private static string? FormatMetric(double? value, string unit) =>
        value.HasValue ? $"{value.Value:0.0} {unit}" : null;

    private static string? FormatPing(NetworkCheckState? state, double? milliseconds) => state switch
    {
        NetworkCheckState.Success => FormatMetric(milliseconds, "ms"),
        NetworkCheckState.Failure => "✕ Başarısız",
        NetworkCheckState.Timeout => "⚠ Zaman aşımı",
        _ => null
    };

    private static string? FormatUpdateStatus(WindowsUpdateQueryState? state, int? pendingCount) => state switch
    {
        WindowsUpdateQueryState.Succeeded when pendingCount == 0 => "✓ Güncel",
        WindowsUpdateQueryState.Succeeded when pendingCount.HasValue => $"⚠ {pendingCount.Value} güncelleme",
        _ => null
    };

    private static string? FormatSecurityStatus(string? status) => status switch
    {
        "İyi" => "✓ İyi",
        "Dikkat" => "⚠ Dikkat",
        "Kontrol Edilemedi" => "-- Kontrol Edilemedi",
        _ => status
    };

    private static Brush ResolveMetricBrush(DashboardMetricSeverity severity) => severity switch
    {
        DashboardMetricSeverity.NormalBlue => ResolveBrush("AccentBrush", Brushes.DodgerBlue),
        DashboardMetricSeverity.NormalGreen => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
        DashboardMetricSeverity.Warning => ResolveBrush("WarningBrush", Brushes.Orange),
        DashboardMetricSeverity.High => ResolveBrush("HighBrush", Brushes.OrangeRed),
        DashboardMetricSeverity.Critical => ResolveBrush("CriticalBrush", Brushes.Red),
        _ => ResolveBrush("MutedTextBrush", Brushes.SlateGray)
    };

    private static Brush ResolveHealthBrush(SystemHealthStatusLevel level) => level switch
    {
        SystemHealthStatusLevel.Good => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
        SystemHealthStatusLevel.Attention => ResolveBrush("WarningBrush", Brushes.Orange),
        SystemHealthStatusLevel.High => ResolveBrush("HighBrush", Brushes.OrangeRed),
        SystemHealthStatusLevel.Critical => ResolveBrush("CriticalBrush", Brushes.Red),
        _ => ResolveBrush("MutedTextBrush", Brushes.SlateGray)
    };

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private sealed record DashboardUpdate(
        DashboardViewModel ViewModel,
        DashboardSnapshot Snapshot,
        DashboardHistoryUpdate HistoryUpdate,
        IReadOnlyList<DiagnosticResult> Findings,
        SystemHealthSnapshot Health);
}
