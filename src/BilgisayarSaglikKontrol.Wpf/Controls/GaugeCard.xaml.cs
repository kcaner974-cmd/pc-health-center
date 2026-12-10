using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class GaugeCard : UserControl
{
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double?),
            typeof(GaugeCard),
            new PropertyMetadata(null));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(GaugeCard),
            new PropertyMetadata(0D));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(GaugeCard),
            new PropertyMetadata(100D));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(
            nameof(AccentBrush),
            typeof(Brush),
            typeof(GaugeCard),
            new PropertyMetadata(Brushes.DodgerBlue));

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(
            nameof(Title),
            typeof(string),
            typeof(GaugeCard),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty StatusTextProperty =
        DependencyProperty.Register(
            nameof(StatusText),
            typeof(string),
            typeof(GaugeCard),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DetailTextProperty =
        DependencyProperty.Register(
            nameof(DetailText),
            typeof(string),
            typeof(GaugeCard),
            new PropertyMetadata(null));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(
            nameof(Unit),
            typeof(string),
            typeof(GaugeCard),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty Metric1LabelProperty =
        RegisterString(nameof(Metric1Label));

    public static readonly DependencyProperty Metric1ValueProperty =
        RegisterString(nameof(Metric1Value));

    public static readonly DependencyProperty Metric2LabelProperty =
        RegisterString(nameof(Metric2Label));

    public static readonly DependencyProperty Metric2ValueProperty =
        RegisterString(nameof(Metric2Value));

    public static readonly DependencyProperty ActionToolTipProperty =
        RegisterString(nameof(ActionToolTip));

    public static readonly DependencyProperty ShowActionButtonsProperty =
        DependencyProperty.Register(
            nameof(ShowActionButtons),
            typeof(bool),
            typeof(GaugeCard),
            new PropertyMetadata(false));

    public static readonly DependencyProperty FindingCountProperty =
        DependencyProperty.Register(
            nameof(FindingCount),
            typeof(int),
            typeof(GaugeCard),
            new PropertyMetadata(0));

    public static readonly DependencyProperty PrimaryActionCommandProperty =
        DependencyProperty.Register(
            nameof(PrimaryActionCommand),
            typeof(ICommand),
            typeof(GaugeCard));

    public static readonly DependencyProperty SecondaryActionCommandProperty =
        DependencyProperty.Register(
            nameof(SecondaryActionCommand),
            typeof(ICommand),
            typeof(GaugeCard));

    public GaugeCard()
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

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string StatusText
    {
        get => (string)GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    public string? DetailText
    {
        get => (string?)GetValue(DetailTextProperty);
        set => SetValue(DetailTextProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public string? Metric1Label
    {
        get => (string?)GetValue(Metric1LabelProperty);
        set => SetValue(Metric1LabelProperty, value);
    }

    public string? Metric1Value
    {
        get => (string?)GetValue(Metric1ValueProperty);
        set => SetValue(Metric1ValueProperty, value);
    }

    public string? Metric2Label
    {
        get => (string?)GetValue(Metric2LabelProperty);
        set => SetValue(Metric2LabelProperty, value);
    }

    public string? Metric2Value
    {
        get => (string?)GetValue(Metric2ValueProperty);
        set => SetValue(Metric2ValueProperty, value);
    }

    public string? ActionToolTip
    {
        get => (string?)GetValue(ActionToolTipProperty);
        set => SetValue(ActionToolTipProperty, value);
    }

    public bool ShowActionButtons
    {
        get => (bool)GetValue(ShowActionButtonsProperty);
        set => SetValue(ShowActionButtonsProperty, value);
    }

    public int FindingCount
    {
        get => (int)GetValue(FindingCountProperty);
        set => SetValue(FindingCountProperty, value);
    }

    public ICommand? PrimaryActionCommand
    {
        get => (ICommand?)GetValue(PrimaryActionCommandProperty);
        set => SetValue(PrimaryActionCommandProperty, value);
    }

    public ICommand? SecondaryActionCommand
    {
        get => (ICommand?)GetValue(SecondaryActionCommandProperty);
        set => SetValue(SecondaryActionCommandProperty, value);
    }

    private static DependencyProperty RegisterString(string propertyName) =>
        DependencyProperty.Register(
            propertyName,
            typeof(string),
            typeof(GaugeCard),
            new PropertyMetadata(null));
}
