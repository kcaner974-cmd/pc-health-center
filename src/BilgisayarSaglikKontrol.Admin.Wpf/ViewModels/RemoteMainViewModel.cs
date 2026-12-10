using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteMainViewModel : ViewModelBase
{
    private ViewModelBase _currentViewModel;
    private NavigationItemViewModel _selectedNavigationItem;

    public RemoteMainViewModel(EndpointRowViewModel endpoint, Action? refreshRequested = null)
    {
        Dashboard = new RemoteDashboardViewModel(endpoint);
        refreshRequested ??= () => { };
        NavigationItems =
        [
            new("Genel Bakış", "\uE80F", Dashboard, NavigationDestination.Dashboard),
            new("Bilgisayar Bilgileri", "\uE7F8", new RemoteSystemInfoViewModel(endpoint), NavigationDestination.SystemInformation),
            new("Disk Durumu", "\uEDA2", new RemoteDiskViewModel(endpoint, ReturnToDashboard), NavigationDestination.Disk),
            new("RAM Kullanımı", "\uE964", new RemoteMemoryViewModel(endpoint), NavigationDestination.Memory),
            new("İnternet Bağlantısı", "\uE774", new RemoteNetworkViewModel(endpoint, refreshRequested), NavigationDestination.Network),
            CreateUnavailable("İnternet Hız Testi", "\uE9D9", NavigationDestination.SpeedTest, endpoint),
            CreateUnavailable("CPU ve GPU Sıcaklık", "\uE7A3", NavigationDestination.Temperature, endpoint),
            CreateUnavailable("Güncelleme Kontrolü", "\uE895", NavigationDestination.Updates, endpoint),
            CreateUnavailable("PDF Raporu Oluştur", "\uE8A5", NavigationDestination.Report, endpoint),
            CreateUnavailable("Ayarlar", "\uE713", NavigationDestination.Settings, endpoint)
        ];

        _selectedNavigationItem = NavigationItems[0];
        _selectedNavigationItem.IsSelected = true;
        _currentViewModel = Dashboard;
        NavigateCommand = new RelayCommand(Navigate, parameter => parameter is NavigationItemViewModel);
        ExitCommand = new RelayCommand(_ => CloseRequested?.Invoke());
    }

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; }
    public RemoteDashboardViewModel Dashboard { get; }
    public ICommand NavigateCommand { get; }
    public ICommand ExitCommand { get; }
    public NavigationItemViewModel UpdateNavigationItem => NavigationItems[7];
    public Action? CloseRequested { get; set; }

    public ViewModelBase CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public string ComputerName => Dashboard.ComputerName;

    public void UpdateEndpoint(EndpointRowViewModel endpoint)
    {
        foreach (IRemoteEndpointViewModel page in NavigationItems
                     .Select(item => item.ViewModel)
                     .OfType<IRemoteEndpointViewModel>())
        {
            page.UpdateEndpoint(endpoint);
        }

        foreach (RemoteUnavailableViewModel page in NavigationItems.Select(item => item.ViewModel).OfType<RemoteUnavailableViewModel>())
        {
            page.UpdateComputerName(endpoint.ComputerName);
        }

        RaisePropertyChanged(nameof(ComputerName));
    }

    private static NavigationItemViewModel CreateUnavailable(
        string title,
        string glyph,
        NavigationDestination destination,
        EndpointRowViewModel endpoint) =>
        new(title, glyph, new RemoteUnavailableViewModel(title, endpoint.ComputerName), destination);

    private void Navigate(object? parameter)
    {
        if (parameter is not NavigationItemViewModel destination ||
            ReferenceEquals(destination, _selectedNavigationItem))
        {
            return;
        }

        _selectedNavigationItem.IsSelected = false;
        _selectedNavigationItem = destination;
        _selectedNavigationItem.IsSelected = true;
        CurrentViewModel = destination.ViewModel;
    }

    private void ReturnToDashboard() => Navigate(NavigationItems[0]);
}
