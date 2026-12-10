using System.Windows;
using System.Windows.Controls;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class EmptyStateControl : UserControl
{
    public static readonly DependencyProperty TitleProperty = Register(nameof(Title), "Henüz veri yok");
    public static readonly DependencyProperty DescriptionProperty = Register(nameof(Description), string.Empty);
    public static readonly DependencyProperty IconGlyphProperty = Register(nameof(IconGlyph), "\uE946");

    public EmptyStateControl() => InitializeComponent();

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string IconGlyph { get => (string)GetValue(IconGlyphProperty); set => SetValue(IconGlyphProperty, value); }

    private static DependencyProperty Register(string name, string defaultValue) =>
        DependencyProperty.Register(name, typeof(string), typeof(EmptyStateControl), new PropertyMetadata(defaultValue));
}
