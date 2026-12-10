using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class StatusBadgeControl : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(object), typeof(StatusBadgeControl), new PropertyMetadata(null, OnTextChanged));
    public static readonly DependencyProperty DisplayTextProperty = DependencyProperty.Register(
        nameof(DisplayText), typeof(string), typeof(StatusBadgeControl), new PropertyMetadata(null));
    public static readonly DependencyProperty AccentBrushProperty = DependencyProperty.Register(
        nameof(AccentBrush), typeof(Brush), typeof(StatusBadgeControl), new PropertyMetadata(Brushes.SlateGray));
    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(StatusBadgeControl));
    public static readonly DependencyProperty CommandParameterProperty = DependencyProperty.Register(
        nameof(CommandParameter), typeof(object), typeof(StatusBadgeControl));

    public StatusBadgeControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public object? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string? DisplayText { get => (string?)GetValue(DisplayTextProperty); private set => SetValue(DisplayTextProperty, value); }
    public Brush AccentBrush { get => (Brush)GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    private static void OnTextChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs _) =>
        ((StatusBadgeControl)dependencyObject).RefreshDisplayText();

    private void RefreshDisplayText() =>
        DisplayText = Text is null ? null : LocalizedText.Translate(Text.ToString()!);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        LocalizedText.LanguageChanged += OnLanguageChanged;
        RefreshDisplayText();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) =>
        LocalizedText.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, EventArgs e) => RefreshDisplayText();
}
