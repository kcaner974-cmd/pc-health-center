using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class MemoryViewModel : AsyncActivatableViewModel
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private const int ProcessRefreshTicks = 5;
    private readonly IMemoryMetricsService _memoryMetricsService;
    private readonly ISystemInformationService _systemInformationService;
    private readonly SynchronizationContext _uiContext;
    private string? _loadingMessage;
    private double? _usagePercentage;
    private string _usageStatus = "--";
    private Brush _usageAccentBrush;
    private string? _totalMemory;
    private string? _usedMemory;
    private string? _availableMemory;
    private string? _totalSlotCountSummary;
    private string? _usedSlotCountSummary;
    private string? _memoryTypeSummary;
    private string? _totalCapacitySummary;

    public MemoryViewModel(
        IMemoryMetricsService memoryMetricsService,
        ISystemInformationService systemInformationService)
    {
        _memoryMetricsService = memoryMetricsService
            ?? throw new ArgumentNullException(nameof(memoryMetricsService));
        _systemInformationService = systemInformationService
            ?? throw new ArgumentNullException(nameof(systemInformationService));
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _usageAccentBrush = ResolveBrush("MutedTextBrush", Brushes.SlateGray);
    }

    public string? LoadingMessage { get => _loadingMessage; private set => SetProperty(ref _loadingMessage, value); }
    public double? UsagePercentage { get => _usagePercentage; private set => SetProperty(ref _usagePercentage, value); }
    public string UsageStatus { get => _usageStatus; private set => SetProperty(ref _usageStatus, value); }
    public Brush UsageAccentBrush { get => _usageAccentBrush; private set => SetProperty(ref _usageAccentBrush, value); }
    public string? TotalMemory { get => _totalMemory; private set => SetProperty(ref _totalMemory, value); }
    public string? UsedMemory { get => _usedMemory; private set => SetProperty(ref _usedMemory, value); }
    public string? AvailableMemory { get => _availableMemory; private set => SetProperty(ref _availableMemory, value); }
    public string? TotalSlotCountSummary { get => _totalSlotCountSummary; private set => SetProperty(ref _totalSlotCountSummary, value); }
    public string? UsedSlotCountSummary { get => _usedSlotCountSummary; private set => SetProperty(ref _usedSlotCountSummary, value); }
    public string? MemoryTypeSummary { get => _memoryTypeSummary; private set => SetProperty(ref _memoryTypeSummary, value); }
    public string? TotalCapacitySummary { get => _totalCapacitySummary; private set => SetProperty(ref _totalCapacitySummary, value); }

    public ObservableCollection<MemorySlotViewModel> MemorySlots { get; } = [];
    public ObservableCollection<ProcessMemoryViewModel> TopProcesses { get; } = [];

    protected override void OnActivating()
    {
        LoadingMessage = "Bellek bilgileri yükleniyor...";
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        Task hardwareTask = LoadMemoryHardwareAsync(cancellationToken);
        Task liveTask = RunLiveMonitoringAsync(cancellationToken);
        await Task.WhenAll(hardwareTask, liveTask).ConfigureAwait(false);
    }

    protected override void OnActivationFailed(Exception exception)
    {
        _uiContext.Post(
            _ => LoadingMessage = "Bellek bilgilerinin bir bölümü alınamadı.",
            null);
    }

    private async Task LoadMemoryHardwareAsync(CancellationToken cancellationToken)
    {
        MemoryHardwareInfo hardware = await _systemInformationService
            .GetMemoryHardwareAsync(cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        _uiContext.Post(
            static state =>
            {
                var update = (MemoryHardwareUpdate)state!;
                if (!update.ViewModel.IsDisposed
                    && !update.CancellationToken.IsCancellationRequested)
                {
                    update.ViewModel.ApplyMemoryHardware(update.Hardware);
                }
            },
            new MemoryHardwareUpdate(this, hardware, cancellationToken));
    }

    private async Task RunLiveMonitoringAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(RefreshInterval);
        int tick = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                PhysicalMemoryMetrics memory = await _memoryMetricsService
                    .GetMetricsAsync(cancellationToken)
                    .ConfigureAwait(false);
                IReadOnlyList<ProcessMemoryGroup>? processes = null;
                if (tick % ProcessRefreshTicks == 0)
                {
                    try
                    {
                        processes = await _memoryMetricsService
                            .GetTopProcessesAsync(10, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        LogLiveFailure("süreç listesi", exception);
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                _uiContext.Post(
                    static state =>
                    {
                        var update = (MemoryLiveUpdate)state!;
                        if (!update.ViewModel.IsDisposed
                            && !update.CancellationToken.IsCancellationRequested)
                        {
                            update.ViewModel.ApplyLiveSnapshot(update.Memory, update.Processes);
                        }
                    },
                    new MemoryLiveUpdate(
                        this,
                        memory,
                        processes,
                        cancellationToken));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                LogLiveFailure("bellek metriği", exception);
            }

            tick++;

            if (!await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                break;
            }
        }
    }

    private void ApplyLiveSnapshot(
        PhysicalMemoryMetrics memory,
        IReadOnlyList<ProcessMemoryGroup>? processes)
    {
        UsagePercentage = Math.Round(memory.UsagePercent, 1);
        TotalMemory = FormatBytes(memory.TotalBytes);
        UsedMemory = FormatBytes(memory.UsedBytes);
        AvailableMemory = FormatBytes(memory.AvailableBytes);

        DashboardMetricState state = DashboardMetricStatusPolicy.EvaluateMemory(
            UsagePercentage);
        UsageStatus = state.StatusText;
        UsageAccentBrush = ResolveMetricBrush(state.Severity);

        if (processes is not null)
        {
            ReplaceTopProcesses(processes);
        }

        LoadingMessage = null;
    }

    private void ApplyMemoryHardware(MemoryHardwareInfo hardware)
    {
        MemorySlots.Clear();
        foreach (MemoryModuleInfo module in hardware.Modules)
        {
            MemorySlots.Add(new MemorySlotViewModel
            {
                Slot = module.Slot,
                Capacity = FormatBytes(module.CapacityBytes),
                Type = module.MemoryType ?? "Bilinmiyor",
                Speed = FormatSpeed(module.SpeedMhz),
                ConfiguredSpeed = FormatSpeed(module.ConfiguredSpeedMhz),
                Manufacturer = module.Manufacturer ?? "Bilinmiyor",
                PartNumber = module.PartNumber ?? "Bilinmiyor"
            });
        }

        TotalSlotCountSummary = hardware.TotalSlotCount?.ToString(CultureInfo.CurrentCulture);
        UsedSlotCountSummary = hardware.Modules.Count.ToString(CultureInfo.CurrentCulture);
        MemoryTypeSummary = JoinDistinct(hardware.Modules.Select(module => module.MemoryType));
        TotalCapacitySummary = FormatBytes(
            hardware.Modules.Aggregate(
                0UL,
                static (total, module) => total + (module.CapacityBytes ?? 0UL)));
    }

    private void ReplaceTopProcesses(IReadOnlyList<ProcessMemoryGroup> processes)
    {
        TopProcesses.Clear();
        foreach (ProcessMemoryGroup process in processes)
        {
            TopProcesses.Add(new ProcessMemoryViewModel
            {
                ProcessName = process.DisplayName,
                Memory = FormatBytes((ulong)Math.Max(0L, process.WorkingSetBytes)),
                Usage = string.Format(
                    CultureInfo.CurrentCulture,
                    "%{0:N1}",
                    process.PercentOfTotalMemory)
            });
        }
    }

    private static string? FormatBytes(ulong? bytes) =>
        bytes.HasValue ? FormatBytes(bytes.Value) : null;

    private static string FormatBytes(ulong bytes) =>
        string.Format(
            CultureInfo.CurrentCulture,
            "{0:N1} GB",
            bytes / 1_073_741_824D);

    private static string? FormatSpeed(uint? speed) =>
        speed.HasValue
            ? $"{speed.Value.ToString(CultureInfo.CurrentCulture)} MT/s"
            : null;

    private static string? JoinDistinct(IEnumerable<string?> values)
    {
        string result = string.Join(
            ", ",
            values
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static Brush ResolveMetricBrush(DashboardMetricSeverity severity) =>
        severity switch
        {
            DashboardMetricSeverity.NormalGreen => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            DashboardMetricSeverity.Warning => ResolveBrush("WarningBrush", Brushes.Orange),
            DashboardMetricSeverity.High => ResolveBrush("HighBrush", Brushes.OrangeRed),
            DashboardMetricSeverity.Critical => ResolveBrush("CriticalBrush", Brushes.Red),
            _ => ResolveBrush("MutedTextBrush", Brushes.SlateGray)
        };

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private static void LogLiveFailure(string component, Exception exception)
    {
        string message = $"RAM ekranı {component} okunamadı: {exception}";
        Debug.WriteLine(message);
        Trace.TraceError(message);
    }

    private sealed record MemoryHardwareUpdate(
        MemoryViewModel ViewModel,
        MemoryHardwareInfo Hardware,
        CancellationToken CancellationToken);

    private sealed record MemoryLiveUpdate(
        MemoryViewModel ViewModel,
        PhysicalMemoryMetrics Memory,
        IReadOnlyList<ProcessMemoryGroup>? Processes,
        CancellationToken CancellationToken);
}
