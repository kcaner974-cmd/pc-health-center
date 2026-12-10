using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class TemperatureCardControl : UserControl
{
    public static readonly DependencyProperty TitleProperty = RegisterString(nameof(Title));
    public static readonly DependencyProperty HardwareNameProperty = RegisterString(nameof(HardwareName));
    public static readonly DependencyProperty StatusTextProperty = RegisterString(nameof(StatusText));
    public static readonly DependencyProperty MaximumTemperatureProperty = RegisterString(nameof(MaximumTemperature));
    public static readonly DependencyProperty FanSpeedProperty = RegisterString(nameof(FanSpeed));
    public static readonly DependencyProperty ClockSpeedProperty = RegisterString(nameof(ClockSpeed));
    public static readonly DependencyProperty UsageProperty = RegisterString(nameof(Usage));
    public static readonly DependencyProperty TemperatureProperty = DependencyProperty.Register(
        nameof(Temperature), typeof(double?), typeof(TemperatureCardControl), new PropertyMetadata(null));
    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(TemperatureCardControl), new PropertyMetadata(Brushes.DodgerBlue));
    public static readonly DependencyProperty StatusAccentBrushProperty = DependencyProperty.Register(
        nameof(StatusAccentBrush), typeof(Brush), typeof(TemperatureCardControl), new PropertyMetadata(Brushes.SlateGray));

    public TemperatureCardControl() => InitializeComponent();

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string HardwareName { get => (string)GetValue(HardwareNameProperty); set => SetValue(HardwareNameProperty, value); }
    public string StatusText { get => (string)GetValue(StatusTextProperty); set => SetValue(StatusTextProperty, value); }
    public string MaximumTemperature { get => (string)GetValue(MaximumTemperatureProperty); set => SetValue(MaximumTemperatureProperty, value); }
    public string FanSpeed { get => (string)GetValue(FanSpeedProperty); set => SetValue(FanSpeedProperty, value); }
    public string ClockSpeed { get => (string)GetValue(ClockSpeedProperty); set => SetValue(ClockSpeedProperty, value); }
    public string Usage { get => (string)GetValue(UsageProperty); set => SetValue(UsageProperty, value); }
    public double? Temperature { get => (double?)GetValue(TemperatureProperty); set => SetValue(TemperatureProperty, value); }
    public Brush AccentBrush { get => (Brush)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public Brush StatusAccentBrush { get => (Brush)GetValue(StatusAccentBrushProperty); set => SetValue(StatusAccentBrushProperty, value); }

    private static DependencyProperty RegisterString(string name) =>
        DependencyProperty.Register(name, typeof(string), typeof(TemperatureCardControl), new PropertyMetadata(string.Empty));
}
