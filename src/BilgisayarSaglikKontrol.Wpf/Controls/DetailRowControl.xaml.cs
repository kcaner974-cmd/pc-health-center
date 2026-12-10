using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class DetailRowControl : UserControl
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label), typeof(string), typeof(DetailRowControl), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(object), typeof(DetailRowControl), new PropertyMetadata(null));
    public static readonly DependencyProperty ValueBrushProperty = DependencyProperty.Register(
        nameof(ValueBrush), typeof(Brush), typeof(DetailRowControl), new PropertyMetadata(null));

    public DetailRowControl()
    {
        InitializeComponent();
        SetResourceReference(ValueBrushProperty, "PrimaryTextBrush");
    }

    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public object? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush? ValueBrush { get => (Brush?)GetValue(ValueBrushProperty); set => SetValue(ValueBrushProperty, value); }
}
