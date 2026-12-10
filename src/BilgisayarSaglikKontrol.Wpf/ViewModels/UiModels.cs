using System.Windows.Media;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class DetailItemViewModel
{
    public string Label { get; init; } = string.Empty;
    public object? Value { get; init; }
}

public sealed class DiskUsageCategoryViewModel
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public long UsedBytes { get; init; }
    public Brush? AccentBrush { get; init; }
}

public sealed class DiskCardViewModel : ObservableObject
{
    private bool _isSelected;

    public DiskInfo Disk { get; init; } = null!;
    public string? Name { get; init; }
    public string? VolumeLabel { get; init; }
    public string? FileSystem { get; init; }
    public string? DiskType { get; init; }
    public double? UsagePercentage { get; init; }
    public string? UsedSpace { get; init; }
    public string? FreeSpace { get; init; }
    public string? TotalSpace { get; init; }
    public string? StatusText { get; init; }
    public Brush? AccentBrush { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class MemorySlotViewModel
{
    public string? Slot { get; init; }
    public string? Capacity { get; init; }
    public string? Type { get; init; }
    public string? Speed { get; init; }
    public string? ConfiguredSpeed { get; init; }
    public string? Manufacturer { get; init; }
    public string? PartNumber { get; init; }
    public string? Status { get; init; }
}

public sealed class ProcessMemoryViewModel
{
    public string? ProcessName { get; init; }
    public string? Memory { get; init; }
    public string? Usage { get; init; }
}

public sealed class NetworkCheckViewModel
{
    public string? Name { get; init; }
    public string? Result { get; init; }
    public string? Detail { get; init; }
    public Brush? StatusBrush { get; init; }
}

public sealed class SpeedTestHistoryItemViewModel
{
    public string? Timestamp { get; init; }
    public string? Download { get; init; }
    public string? Upload { get; init; }
    public string? Ping { get; init; }
}

public sealed class UpdateItemViewModel : ObservableObject
{
    private bool _isSelected = true;

    public WindowsUpdateIdentity? Identity { get; init; }
    public string? Title { get; init; }
    public string? KbArticle { get; init; }
    public string? Category { get; init; }
    public string? Size { get; init; }
    public string? Status { get; init; }
    public string? Restart { get; init; }
    public string? Severity { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class UpdateHistoryItemViewModel
{
    public string? Date { get; init; }
    public string? Title { get; init; }
    public string? Operation { get; init; }
    public string? Result { get; init; }
}

public sealed class DisplayDriverViewModel
{
    public string? Name { get; init; }
    public string? Manufacturer { get; init; }
    public string? InstalledVersion { get; init; }
    public string? DriverDate { get; init; }
    public string? DeviceStatus { get; init; }
}

public sealed class ChartPointViewModel
{
    public DateTimeOffset Timestamp { get; init; }
    public double? PrimaryValue { get; init; }
    public double? SecondaryValue { get; init; }
}
