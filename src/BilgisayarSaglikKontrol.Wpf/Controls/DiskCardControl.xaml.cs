using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class DiskCardControl : UserControl
{
    public static readonly DependencyProperty DiskNameProperty = RegisterString(nameof(DiskName));
    public static readonly DependencyProperty VolumeLabelProperty = RegisterString(nameof(VolumeLabel));
    public static readonly DependencyProperty FileSystemProperty = RegisterString(nameof(FileSystem));
    public static readonly DependencyProperty DiskTypeProperty = RegisterString(nameof(DiskType));
    public static readonly DependencyProperty UsedSpaceProperty = RegisterString(nameof(UsedSpace));
    public static readonly DependencyProperty FreeSpaceProperty = RegisterString(nameof(FreeSpace));
    public static readonly DependencyProperty TotalSpaceProperty = RegisterString(nameof(TotalSpace));
    public static readonly DependencyProperty StatusTextProperty = RegisterString(nameof(StatusText));
    public static readonly DependencyProperty UsagePercentageProperty = DependencyProperty.Register(
        nameof(UsagePercentage), typeof(double?), typeof(DiskCardControl), new PropertyMetadata(null));
    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(DiskCardControl), new PropertyMetadata(Brushes.DodgerBlue));
    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(
        nameof(IsSelected), typeof(bool), typeof(DiskCardControl), new PropertyMetadata(false));
    public static readonly DependencyProperty IsSystemDriveProperty = DependencyProperty.Register(
        nameof(IsSystemDrive), typeof(bool), typeof(DiskCardControl), new PropertyMetadata(false));

    public DiskCardControl() => InitializeComponent();

    public string DiskName { get => (string)GetValue(DiskNameProperty); set => SetValue(DiskNameProperty, value); }
    public string VolumeLabel { get => (string)GetValue(VolumeLabelProperty); set => SetValue(VolumeLabelProperty, value); }
    public string FileSystem { get => (string)GetValue(FileSystemProperty); set => SetValue(FileSystemProperty, value); }
    public string DiskType { get => (string)GetValue(DiskTypeProperty); set => SetValue(DiskTypeProperty, value); }
    public string UsedSpace { get => (string)GetValue(UsedSpaceProperty); set => SetValue(UsedSpaceProperty, value); }
    public string FreeSpace { get => (string)GetValue(FreeSpaceProperty); set => SetValue(FreeSpaceProperty, value); }
    public string TotalSpace { get => (string)GetValue(TotalSpaceProperty); set => SetValue(TotalSpaceProperty, value); }
    public string StatusText { get => (string)GetValue(StatusTextProperty); set => SetValue(StatusTextProperty, value); }
    public double? UsagePercentage { get => (double?)GetValue(UsagePercentageProperty); set => SetValue(UsagePercentageProperty, value); }
    public Brush AccentBrush { get => (Brush)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public bool IsSelected { get => (bool)GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public bool IsSystemDrive { get => (bool)GetValue(IsSystemDriveProperty); set => SetValue(IsSystemDriveProperty, value); }

    private static DependencyProperty RegisterString(string name) =>
        DependencyProperty.Register(name, typeof(string), typeof(DiskCardControl), new PropertyMetadata(string.Empty));
}
