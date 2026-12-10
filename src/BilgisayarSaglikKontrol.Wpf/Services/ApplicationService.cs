using System.Windows;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class ApplicationService : IApplicationService
{
    public void Shutdown() => Application.Current.Shutdown();
}
