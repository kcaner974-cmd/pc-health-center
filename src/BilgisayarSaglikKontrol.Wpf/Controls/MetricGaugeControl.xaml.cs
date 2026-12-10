using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class MetricGaugeControl : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double?),
            typeof(MetricGaugeControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(MetricGaugeControl),
            new PropertyMetadata(0D));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(MetricGaugeControl),
            new PropertyMetadata(100D));

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(
            nameof(Title),
            typeof(string),
            typeof(MetricGaugeControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty IconSourceProperty =
        DependencyProperty.Register(
            nameof(IconSource),
            typeof(ImageSource),
            typeof(MetricGaugeControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty IconSizeProperty =
        DependencyProperty.Register(
            nameof(IconSize),
            typeof(double),
            typeof(MetricGaugeControl),
            new PropertyMetadata(27D));

    public static readonly DependencyProperty StatusTextProperty =
        DependencyProperty.Register(
            nameof(StatusText),
            typeof(string),
            typeof(MetricGaugeControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(MetricGaugeControl),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty EmptyTextProperty =
        DependencyProperty.Register(
            nameof(EmptyText),
            typeof(string),
            typeof(MetricGaugeControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(
            nameof(AccentBrush),
            typeof(Brush),
            typeof(MetricGaugeControl),
            new PropertyMetadata(Brushes.DodgerBlue));

    public static readonly DependencyProperty StatusAccentBrushProperty =
        DependencyProperty.Register(
            nameof(StatusAccentBrush),
            typeof(Brush),
            typeof(MetricGaugeControl),
            new PropertyMetadata(Brushes.DodgerBlue));

    public static readonly DependencyProperty ShowSurfaceProperty =
        DependencyProperty.Register(
            nameof(ShowSurface),
            typeof(bool),
            typeof(MetricGaugeControl),
            new PropertyMetadata(true));

    public MetricGaugeControl()
    {
        InitializeComponent();
    }

    public double? Value
    {
        get => (double?)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public string? Title
    {
        get => (string?)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public string? StatusText
    {
        get => (string?)GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public string? EmptyText
    {
        get => (string?)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public Brush StatusAccentBrush
    {
        get => (Brush)GetValue(StatusAccentBrushProperty);
        set => SetValue(StatusAccentBrushProperty, value);
    }

    public bool ShowSurface
    {
        get => (bool)GetValue(ShowSurfaceProperty);
        set => SetValue(ShowSurfaceProperty, value);
    }
}
