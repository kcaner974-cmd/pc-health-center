namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface ITemperatureUserInteractionService
{
    bool ConfirmElevatedSensorAccess();

    bool ConfirmPawnIoInstallation();

    void ShowInformation(string message, string title);

    void ShowError(string message);

    void OpenReportsFolder();
}
