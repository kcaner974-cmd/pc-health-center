using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class MetricCard : UserControl
{
    public static readonly DependencyProperty TitleProperty = RegisterString(nameof(Title));
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(object), typeof(MetricCard), new PropertyMetadata(null));
    public static readonly DependencyProperty SubtitleProperty = RegisterString(nameof(Subtitle));
    public static readonly DependencyProperty UnitProperty = RegisterString(nameof(Unit));
    public static readonly DependencyProperty FooterTextProperty = RegisterString(nameof(FooterText));
    public static readonly DependencyProperty IconGlyphProperty = RegisterString(nameof(IconGlyph));
    public static readonly DependencyProperty IconSourceProperty = DependencyProperty.Register(
        nameof(IconSource), typeof(ImageSource), typeof(MetricCard), new PropertyMetadata(null));
    public static readonly DependencyProperty IconSizeProperty = DependencyProperty.Register(
        nameof(IconSize), typeof(double), typeof(MetricCard), new PropertyMetadata(38D));
    public static readonly DependencyProperty ProgressValueProperty = DependencyProperty.Register(
        nameof(ProgressValue), typeof(double?), typeof(MetricCard), new PropertyMetadata(null));
    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(MetricCard), new PropertyMetadata(Brushes.DodgerBlue));

    public MetricCard() => InitializeComponent();

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public object? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string FooterText { get => (string)GetValue(FooterTextProperty); set => SetValue(FooterTextProperty, value); }
    public string IconGlyph { get => (string)GetValue(IconGlyphProperty); set => SetValue(IconGlyphProperty, value); }
    public ImageSource? IconSource { get => (ImageSource?)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
    public double IconSize { get => (double)GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }
    public double? ProgressValue { get => (double?)GetValue(ProgressValueProperty); set => SetValue(ProgressValueProperty, value); }
    public Brush AccentBrush { get => (Brush)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }

    private static DependencyProperty RegisterString(string name) =>
        DependencyProperty.Register(name, typeof(string), typeof(MetricCard), new PropertyMetadata(string.Empty));
}
