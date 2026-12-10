using BilgisayarSaglikKontrol.Admin.Wpf.Configuration;
using BilgisayarSaglikKontrol.Admin.Wpf.Services;
using BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;
using System.Net.Http;
using System.Windows;

namespace BilgisayarSaglikKontrol.Admin.Wpf;

public partial class App : Application
{
    private HttpClient? _httpClient;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AdminSettings settings = AdminSettings.Load();
        _httpClient = new HttpClient
        {
            BaseAddress = settings.ServerBaseUri,
            Timeout = TimeSpan.FromSeconds(settings.RequestTimeoutSeconds)
        };

        var apiClient = new EndpointApiClient(_httpClient);
        var viewModel = new MainViewModel(
            apiClient,
            TimeSpan.FromSeconds(settings.RefreshIntervalSeconds),
            settings.ServerBaseUri.Authority);
        var window = new MainWindow(viewModel);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _httpClient?.Dispose();
        base.OnExit(e);
    }
}
