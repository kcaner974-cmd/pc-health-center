using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteUnavailableViewModel(
    string pageTitle,
    string computerName) : ViewModelBase
{
    public string PageTitle { get; } = pageTitle;

    public string ComputerName { get; private set; } = computerName;

    public string Message =>
        $"{ComputerName} için bu sayfanın uzak telemetrisi henüz Agent'a eklenmedi.";

    public void UpdateComputerName(string computerName)
    {
        if (string.Equals(ComputerName, computerName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ComputerName = computerName;
        RaisePropertyChanged(nameof(ComputerName));
        RaisePropertyChanged(nameof(Message));
    }
}
