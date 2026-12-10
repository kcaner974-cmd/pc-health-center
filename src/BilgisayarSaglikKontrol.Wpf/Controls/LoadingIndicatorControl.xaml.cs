using System.Windows;
using System.Windows.Controls;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class LoadingIndicatorControl : UserControl
{
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(LoadingIndicatorControl), new PropertyMetadata("Yükleniyor..."));

    public LoadingIndicatorControl() => InitializeComponent();

    public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
}
