namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public enum NavigationDestination
{
    Dashboard,
    SystemInformation,
    Disk,
    Memory,
    Network,
    SpeedTest,
    Temperature,
    Updates,
    Report,
    Settings
}

public sealed class NavigationItemViewModel : ObservableObject
{
    private bool _isSelected;
    private string _title;

    public NavigationItemViewModel(
        string title,
        string iconGlyph,
        ViewModelBase viewModel,
        NavigationDestination destination)
    {
        _title = title;
        IconGlyph = iconGlyph;
        ViewModel = viewModel;
        Destination = destination;
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string IconGlyph { get; }

    public ViewModelBase ViewModel { get; }

    public NavigationDestination Destination { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
