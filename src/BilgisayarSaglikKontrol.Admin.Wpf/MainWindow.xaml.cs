using BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Admin.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private BilgisayarSaglikKontrol.Wpf.MainWindow? _endpointDashboardWindow;
    private RemoteMainViewModel? _remoteMainViewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _viewModel.StartAsync();
    }

    private void OnEndpointGridPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (FindParent<DataGridRow>(e.OriginalSource as DependencyObject) is not { Item: EndpointRowViewModel endpoint })
        {
            return;
        }

        _viewModel.SelectedEndpoint = endpoint;
        OpenEndpointDashboard(endpoint);
    }

    private void OnOpenEndpointClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: EndpointRowViewModel endpoint })
        {
            _viewModel.SelectedEndpoint = endpoint;
            OpenEndpointDashboard(endpoint);
            e.Handled = true;
        }
    }

    private void OpenEndpointDashboard(EndpointRowViewModel endpoint)
    {
        if (_endpointDashboardWindow is not null)
        {
            _remoteMainViewModel?.UpdateEndpoint(endpoint);
            _endpointDashboardWindow.Title = RemoteWindowTitle(endpoint.ComputerName);
            if (_endpointDashboardWindow.WindowState == WindowState.Minimized)
            {
                _endpointDashboardWindow.WindowState = WindowState.Normal;
            }

            _endpointDashboardWindow.Activate();
            return;
        }

        _remoteMainViewModel = new RemoteMainViewModel(
            endpoint,
            () => _viewModel.RefreshCommand.Execute(null));
        _endpointDashboardWindow = new BilgisayarSaglikKontrol.Wpf.MainWindow
        {
            Owner = this,
            DataContext = _remoteMainViewModel,
            Title = RemoteWindowTitle(endpoint.ComputerName),
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        _remoteMainViewModel.CloseRequested = _endpointDashboardWindow.Close;
        _endpointDashboardWindow.Closed += (_, _) =>
        {
            _endpointDashboardWindow = null;
            _remoteMainViewModel = null;
        };
        _endpointDashboardWindow.Show();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedEndpoint) &&
            _endpointDashboardWindow is not null &&
            _viewModel.SelectedEndpoint is { } endpoint)
        {
            _remoteMainViewModel?.UpdateEndpoint(endpoint);
            _endpointDashboardWindow.Title = RemoteWindowTitle(endpoint.ComputerName);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _endpointDashboardWindow?.Close();
        _viewModel.Dispose();
    }

    private static string RemoteWindowTitle(string computerName) =>
        $"Bilgisayar Sağlık Kontrol Merkezi — {computerName} (Uzak)";

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T match)
            {
                return match;
            }

            child = VisualTreeHelper.GetParent(child);
        }

        return null;
    }
}
