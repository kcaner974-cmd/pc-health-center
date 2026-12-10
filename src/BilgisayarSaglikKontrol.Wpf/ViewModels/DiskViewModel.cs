using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class DiskViewModel : AsyncActivatableViewModel
{
    private readonly IDiskMetricsService _diskMetricsService;
    private readonly IDiskUsageAnalysisService _diskUsageAnalysisService;
    private readonly SynchronizationContext _uiContext;
    private readonly RelayCommand _analyzeDiskCommand;
    private readonly RelayCommand _returnToDashboardCommand;
    private DiskCardViewModel? _selectedDisk;
    private CancellationTokenSource? _usageAnalysisCancellation;
    private bool _isUsageAnalysisLoading;
    private string? _loadingMessage;
    private string _usageAnalysisStatus = "Klasör kullanımını görmek için analizi başlatın.";
    private string _emptyMessage = "Hazır sabit disk bulunamadı.";

    public DiskViewModel(
        IDiskMetricsService diskMetricsService,
        IDiskUsageAnalysisService diskUsageAnalysisService,
        Action? returnToDashboard = null)
    {
        _diskMetricsService = diskMetricsService
            ?? throw new ArgumentNullException(nameof(diskMetricsService));
        _diskUsageAnalysisService = diskUsageAnalysisService
            ?? throw new ArgumentNullException(nameof(diskUsageAnalysisService));
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        SelectDiskCommand = new RelayCommand(
            parameter => SelectDisk((DiskCardViewModel)parameter!),
            parameter => parameter is DiskCardViewModel);
        _analyzeDiskCommand = new RelayCommand(
            _ => StartSelectedDiskUsageAnalysis(),
            _ => _selectedDisk is not null && !IsUsageAnalysisLoading);
        _returnToDashboardCommand = new RelayCommand(
            _ => returnToDashboard?.Invoke(),
            _ => returnToDashboard is not null);
    }

    public ObservableCollection<DiskCardViewModel> Disks { get; } = [];
    public ObservableCollection<DetailItemViewModel> SelectedDiskProperties { get; } = [];
    public ObservableCollection<DiskUsageCategoryViewModel> UsageCategories { get; } = [];

    public ICommand SelectDiskCommand { get; }
    public ICommand AnalyzeDiskCommand => _analyzeDiskCommand;
    public ICommand ReturnToDashboardCommand => _returnToDashboardCommand;

    public string? LoadingMessage
    {
        get => _loadingMessage;
        private set => SetProperty(ref _loadingMessage, value);
    }

    public string EmptyMessage
    {
        get => _emptyMessage;
        private set => SetProperty(ref _emptyMessage, value);
    }

    public bool IsUsageAnalysisLoading
    {
        get => _isUsageAnalysisLoading;
        private set
        {
            if (SetProperty(ref _isUsageAnalysisLoading, value))
            {
                _analyzeDiskCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string UsageAnalysisStatus
    {
        get => _usageAnalysisStatus;
        private set => SetProperty(ref _usageAnalysisStatus, value);
    }

    protected override void OnActivating()
    {
        LoadingMessage = "Disk bilgileri yükleniyor...";
        EmptyMessage = string.Empty;
    }

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<DiskInfo> disks = await _diskMetricsService
            .GetFixedDrivesAsync(cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        _uiContext.Post(
            static state =>
            {
                var update = (DiskUpdate)state!;
                if (!update.ViewModel.IsDisposed
                    && !update.CancellationToken.IsCancellationRequested)
                {
                    update.ViewModel.ApplyDisks(update.Disks);
                }
            },
            new DiskUpdate(this, disks, cancellationToken));
    }

    protected override void OnActivationFailed(Exception exception)
    {
        _uiContext.Post(
            _ =>
            {
                LoadingMessage = null;
                EmptyMessage = "Disk bilgileri alınamadı.";
            },
            null);
    }

    private void ApplyDisks(IReadOnlyList<DiskInfo> disks)
    {
        CancelUsageAnalysis();
        Disks.Clear();
        SelectedDiskProperties.Clear();
        UsageCategories.Clear();
        _selectedDisk = null;

        foreach (DiskInfo disk in disks)
        {
            DashboardMetricState state = DashboardMetricStatusPolicy.EvaluateDisk(
                disk.UsagePercent);
            Disks.Add(new DiskCardViewModel
            {
                Disk = disk,
                Name = disk.DriveLetter.TrimEnd('\\'),
                VolumeLabel = string.IsNullOrWhiteSpace(disk.VolumeLabel)
                    ? null
                    : disk.VolumeLabel,
                FileSystem = disk.FileSystem,
                DiskType = disk.PhysicalDiskType,
                UsagePercentage = Math.Round(disk.UsagePercent, 1),
                UsedSpace = FormatBytes(disk.UsedBytes),
                FreeSpace = FormatBytes(disk.FreeBytes),
                TotalSpace = FormatBytes(disk.TotalBytes),
                StatusText = state.StatusText,
                AccentBrush = ResolveMetricBrush(state.Severity)
            });
        }

        DiskCardViewModel? initialSelection = Disks.FirstOrDefault(
            disk => disk.Disk.IsSystemDrive) ?? Disks.FirstOrDefault();
        if (initialSelection is not null)
        {
            SelectDisk(initialSelection);
        }

        EmptyMessage = Disks.Count == 0
            ? "Hazır sabit disk bulunamadı."
            : string.Empty;
        LoadingMessage = null;
    }

    private void SelectDisk(DiskCardViewModel disk)
    {
        if (ReferenceEquals(_selectedDisk, disk))
        {
            return;
        }

        if (_selectedDisk is not null)
        {
            _selectedDisk.IsSelected = false;
        }

        _selectedDisk = disk;
        _selectedDisk.IsSelected = true;
        CancelUsageAnalysis();
        UsageCategories.Clear();
        UsageAnalysisStatus = "Klasör kullanımını görmek için analizi başlatın.";
        _analyzeDiskCommand.RaiseCanExecuteChanged();
        DiskInfo info = disk.Disk;
        DashboardMetricState state = DashboardMetricStatusPolicy.EvaluateDisk(
            info.UsagePercent);

        SelectedDiskProperties.Clear();
        AddProperty("Sürücü", info.DriveLetter.TrimEnd('\\'));
        AddProperty("Birim Etiketi", string.IsNullOrWhiteSpace(info.VolumeLabel) ? null : info.VolumeLabel);
        AddProperty("Toplam Kapasite", FormatBytes(info.TotalBytes));
        AddProperty("Kullanılan Alan", FormatBytes(info.UsedBytes));
        AddProperty("Boş Alan", FormatBytes(info.FreeBytes));
        AddProperty("Dosya Sistemi", info.FileSystem);
        AddProperty("Fiziksel Disk Türü", info.PhysicalDiskType);
        AddProperty("Mantıksal Sürücü Türü", info.DriveType);
        AddProperty("Sistem Diski", info.IsSystemDrive ? "Evet" : "Hayır");
        AddProperty(
            "Kullanım",
            string.Format(
                CultureInfo.CurrentCulture,
                "%{0:N1} • {1}",
                info.UsagePercent,
                state.StatusText));

    }

    protected override void OnDeactivating() => CancelUsageAnalysis();

    protected override ValueTask OnDisposedAsync()
    {
        CancelUsageAnalysis();
        return ValueTask.CompletedTask;
    }

    private void StartUsageAnalysis(DiskInfo disk)
    {
        CancelUsageAnalysis();
        UsageCategories.Clear();
        UsageAnalysisStatus = "Klasör kullanımı analiz ediliyor...";
        IsUsageAnalysisLoading = true;

        var cancellation = new CancellationTokenSource();
        _usageAnalysisCancellation = cancellation;
        var progress = new Progress<DiskUsageCategory>(
            category => ApplyUsageAnalysisProgress(disk, category, cancellation));
        _ = LoadUsageAnalysisAsync(disk, progress, cancellation);
    }

    private void StartSelectedDiskUsageAnalysis()
    {
        if (_selectedDisk is not null && !IsUsageAnalysisLoading)
        {
            StartUsageAnalysis(_selectedDisk.Disk);
        }
    }

    private async Task LoadUsageAnalysisAsync(
        DiskInfo disk,
        IProgress<DiskUsageCategory> progress,
        CancellationTokenSource cancellation)
    {
        try
        {
            IReadOnlyList<DiskUsageCategory> categories = await _diskUsageAnalysisService
                .GetTopLevelFolderUsageAsync(
                    disk.DriveLetter,
                    progress,
                    cancellation.Token)
                .ConfigureAwait(false);
            _uiContext.Post(
                static state =>
                {
                    var update = (UsageAnalysisUpdate)state!;
                    if (!update.ViewModel.IsCurrentAnalysis(update.Cancellation))
                    {
                        return;
                    }

                    update.ViewModel.UsageCategories.Clear();
                    foreach (DiskUsageCategory category in update.Categories)
                    {
                        update.ViewModel.AddUsageCategory(update.Disk, category);
                    }

                    update.ViewModel.UsageAnalysisStatus = update.Categories.Count == 0
                        ? "Analiz edilecek erişilebilir klasör bulunamadı."
                        : string.Empty;
                },
                new UsageAnalysisUpdate(this, disk, categories, cancellation));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Drive selection changed or the page was closed.
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning(
                $"Disk kullanım analizi başarısız oldu ({disk.DriveLetter}): {exception.Message}");
            _uiContext.Post(
                static state =>
                {
                    var failure = (UsageAnalysisFailure)state!;
                    if (failure.ViewModel.IsCurrentAnalysis(failure.Cancellation))
                    {
                        failure.ViewModel.UsageAnalysisStatus = "Klasör kullanımı analiz edilemedi.";
                    }
                },
                new UsageAnalysisFailure(this, cancellation));
        }
        finally
        {
            _uiContext.Post(
                static state =>
                {
                    var completion = (UsageAnalysisCompletion)state!;
                    if (ReferenceEquals(
                            completion.ViewModel._usageAnalysisCancellation,
                            completion.Cancellation))
                    {
                        completion.ViewModel._usageAnalysisCancellation = null;
                        completion.ViewModel.IsUsageAnalysisLoading = false;
                    }

                    completion.Cancellation.Dispose();
                },
                new UsageAnalysisCompletion(this, cancellation));
        }
    }

    private void ApplyUsageAnalysisProgress(
        DiskInfo disk,
        DiskUsageCategory category,
        CancellationTokenSource cancellation)
    {
        if (!IsCurrentAnalysis(cancellation) || UsageCategories.Count >= 5)
        {
            return;
        }

        AddUsageCategory(disk, category);
    }

    private void AddUsageCategory(DiskInfo disk, DiskUsageCategory category) =>
        UsageCategories.Add(new DiskUsageCategoryViewModel
        {
            Label = category.Name,
            Value = FormatUsage(category.UsedBytes, disk.TotalBytes),
            UsedBytes = category.UsedBytes,
            AccentBrush = ResolveUsageAccentBrush(UsageCategories.Count)
        });

    private bool IsCurrentAnalysis(CancellationTokenSource cancellation) =>
        !IsDisposed
        && !cancellation.IsCancellationRequested
        && ReferenceEquals(_usageAnalysisCancellation, cancellation);

    private void CancelUsageAnalysis()
    {
        CancellationTokenSource? cancellation = _usageAnalysisCancellation;
        _usageAnalysisCancellation = null;
        cancellation?.Cancel();
        IsUsageAnalysisLoading = false;
        _analyzeDiskCommand.RaiseCanExecuteChanged();
    }

    private void AddProperty(string label, object? value) =>
        SelectedDiskProperties.Add(new DetailItemViewModel
        {
            Label = label,
            Value = value
        });

    private static string FormatBytes(long bytes) =>
        string.Format(
            CultureInfo.CurrentCulture,
            "{0:N1} GB",
            bytes / 1_073_741_824D);

    private static string FormatUsage(long bytes, long totalBytes) =>
        string.Format(
            CultureInfo.CurrentCulture,
            "{0:N1} GB  •  %{1:N1}",
            bytes / 1_073_741_824D,
            totalBytes <= 0 ? 0D : bytes / (double)totalBytes * 100D);

    private static Brush ResolveMetricBrush(DashboardMetricSeverity severity) =>
        severity switch
        {
            DashboardMetricSeverity.NormalGreen => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            DashboardMetricSeverity.Warning => ResolveBrush("WarningBrush", Brushes.Orange),
            DashboardMetricSeverity.High => ResolveBrush("HighBrush", Brushes.OrangeRed),
            DashboardMetricSeverity.Critical => ResolveBrush("CriticalBrush", Brushes.Red),
            _ => ResolveBrush("MutedTextBrush", Brushes.SlateGray)
        };

    private static Brush ResolveUsageAccentBrush(int index) =>
        index switch
        {
            0 => ResolveBrush("AccentBrush", Brushes.DodgerBlue),
            1 => ResolveBrush("NetworkAccentBrush", Brushes.DeepSkyBlue),
            2 => ResolveBrush("RamAccentBrush", Brushes.MediumPurple),
            3 => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            4 => ResolveBrush("WarningBrush", Brushes.Orange),
            _ => ResolveBrush("CriticalBrush", Brushes.IndianRed)
        };

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private sealed record DiskUpdate(
        DiskViewModel ViewModel,
        IReadOnlyList<DiskInfo> Disks,
        CancellationToken CancellationToken);

    private sealed record UsageAnalysisUpdate(
        DiskViewModel ViewModel,
        DiskInfo Disk,
        IReadOnlyList<DiskUsageCategory> Categories,
        CancellationTokenSource Cancellation);

    private sealed record UsageAnalysisFailure(
        DiskViewModel ViewModel,
        CancellationTokenSource Cancellation);

    private sealed record UsageAnalysisCompletion(
        DiskViewModel ViewModel,
        CancellationTokenSource Cancellation);
}
