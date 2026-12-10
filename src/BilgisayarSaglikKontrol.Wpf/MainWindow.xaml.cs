using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf;

public partial class MainWindow : Window
{
    private INotifyPropertyChanged? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        SmoothScrollBehavior.Enable(this);
        LocalizedText.SetObserve(this, true);
        DataContextChanged += OnDataContextChanged;
        ContentRendered += (_, _) => ScheduleLanguageRefresh();
        Closed += (_, _) => DetachViewModel();
        SourceInitialized += (_, _) =>
            NativeWindowThemeService.TryEnableDarkTitleBar(
                new WindowInteropHelper(this).Handle);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        DetachViewModel();
        _viewModel = e.NewValue as INotifyPropertyChanged;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        ScheduleLanguageRefresh();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(e.PropertyName, "CurrentViewModel", StringComparison.Ordinal))
        {
            ScheduleLanguageRefresh();
        }
    }

    private void ScheduleLanguageRefresh()
    {
        Dispatcher.BeginInvoke(
            LocalizedText.Apply,
            DispatcherPriority.ContextIdle,
            this);
    }

    private void DetachViewModel()
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = null;
        }
    }
}
