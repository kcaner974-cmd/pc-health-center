using BilgisayarSaglikKontrol.Admin.Wpf.Configuration;
using BilgisayarSaglikKontrol.Admin.Wpf.Models;
using BilgisayarSaglikKontrol.Admin.Wpf.Services;
using BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;
using BilgisayarSaglikKontrol.Contracts;
using System.Net;
using System.Text;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Multiple drives retain selection across refresh and support legacy telemetry", MultipleDrives),
    ("API iki endpoint yanıtını ayrıştırıyor", ApiParsesEndpointList),
    ("Dashboard online cihazı önce sıralıyor", DashboardSortsOnlineFirst),
    ("Dashboard özet sayaçlarını hesaplıyor", DashboardComputesCounts),
    ("Endpoint dashboard seçilen cihaz verisini kullanıyor", EndpointDashboardUsesSelectedDevice),
    ("Endpoint dashboard metrik durumlarını güvenli eşliyor", EndpointDashboardMapsMetricStates),
    ("Endpoint dashboard genişletilmiş telemetriyi gösteriyor", EndpointDashboardMapsExtendedTelemetry),
    ("Endpoint gerçek WPF uygulama kabuğunda açılıyor", RemoteApplicationShellInitializes),
    ("Uzak sistem disk RAM ve ağ sayfaları gerçek görünümleri kullanıyor", RemotePagesUseApplicationViews),
    ("Server hatasında son bilinen veri korunuyor", FailurePreservesLastKnownData),
    ("Admin configuration güvenli sınırlarla okunuyor", ConfigurationUsesSafeBounds),
    ("Yerel geliştirme ayarları process ortamından okunuyor", ConfigurationUsesProcessOverrides)
};

int passed = 0;
foreach ((string name, Func<Task> run) in tests)
{
    try
    {
        await run();
        Console.WriteLine($"PASS | {name}");
        passed++;
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"FAIL | {name} | {exception.Message}");
    }
}

Console.WriteLine($"TOTAL={tests.Length} PASSED={passed} FAILED={tests.Length - passed}");
return passed == tests.Length ? 0 : 1;

static Task MultipleDrives()
{
    var baseline = StatusWithExtendedTelemetry("CLIENT01");
    var status = baseline with { Telemetry = baseline.Telemetry with { Drives = [
        new("C:", "System", "NTFS", true, 1000, 600, 400, 60),
        new("D:", "Data", "NTFS", false, 2000, 500, 1500, 25)] } };
    var vm = new RemoteDiskViewModel(new EndpointRowViewModel(status));
    Assert(vm.Disks.Count == 2, "Both volumes must be shown.");
    vm.SelectDiskCommand.Execute(vm.Disks[1]);
    vm.UpdateEndpoint(new EndpointRowViewModel(status));
    Assert(vm.Disks[1].IsSelected && Equals(vm.SelectedDiskProperties[0].Value, "D:"), "Selected drive must survive refresh.");
    vm.UpdateEndpoint(new EndpointRowViewModel(baseline));
    Assert(vm.Disks.Count == 1, "Legacy telemetry must still show system disk.");
    vm.UpdateEndpoint(new EndpointRowViewModel(status with { Telemetry = status.Telemetry with { Drives = [] } }));
    Assert(vm.Disks.Count == 0, "Empty inventory must not invent a drive.");
    return Task.CompletedTask;
}

static async Task ApiParsesEndpointList()
{
    string json = """
        [
          {
            "telemetry": {
              "computerName": "CLIENT01",
              "loggedOnUser": "CANERLAB\\user1",
              "domainName": "canerlab.local",
              "localIpAddress": "10.10.10.101",
              "operatingSystem": "Windows",
              "manufacturer": "Microsoft Corporation",
              "model": "Virtual Machine",
              "timestampUtc": "2026-09-01T12:00:00Z",
              "healthScore": null,
              "healthStatus": null,
              "cpuUsagePercent": 10,
              "memoryUsagePercent": 60,
              "systemDiskUsagePercent": 25,
              "internetAvailable": true,
              "activeIssueCount": null,
              "criticalIssueCount": null,
              "warningIssueCount": null
            },
            "lastSeenUtc": "2026-09-01T12:00:01Z",
            "online": true
          },
          {
            "telemetry": {
              "computerName": "CLIENT02",
              "timestampUtc": "2026-09-01T12:00:00Z"
            },
            "lastSeenUtc": "2026-09-01T12:00:01Z",
            "online": false
          }
        ]
        """;
    using var httpClient = new HttpClient(new JsonHandler(json))
    {
        BaseAddress = new Uri("http://127.0.0.1:5080/")
    };
    var client = new EndpointApiClient(httpClient);

    IReadOnlyList<EndpointStatusDto> result = await client.GetEndpointsAsync();
    Assert(result.Count == 2, "Endpoint sayısı yanlış.");
    Assert(result[0].Telemetry.ComputerName == "CLIENT01", "İlk endpoint ayrıştırılamadı.");
    Assert(result[1].Online == false, "Offline alanı ayrıştırılamadı.");
}

static async Task DashboardSortsOnlineFirst()
{
    using var viewModel = new MainViewModel(
        new StaticApiClient([Status("OFFLINE-PC", false), Status("ONLINE-PC", true)]),
        TimeSpan.FromSeconds(30));

    await viewModel.RefreshAsync(CancellationToken.None);
    Assert(viewModel.Endpoints[0].ComputerName == "ONLINE-PC", "Online cihaz ilk sıraya gelmedi.");
    Assert(viewModel.SelectedEndpoint?.ComputerName == "ONLINE-PC", "İlk cihaz seçilmedi.");
}

static async Task DashboardComputesCounts()
{
    using var viewModel = new MainViewModel(
        new StaticApiClient([Status("CLIENT01", true), Status("CLIENT02", false)]),
        TimeSpan.FromSeconds(30));

    await viewModel.RefreshAsync(CancellationToken.None);
    Assert(viewModel.TotalCount == 2, "Toplam cihaz sayısı yanlış.");
    Assert(viewModel.OnlineCount == 1, "Online cihaz sayısı yanlış.");
    Assert(viewModel.OfflineCount == 1, "Offline cihaz sayısı yanlış.");
}

static Task EndpointDashboardUsesSelectedDevice()
{
    EndpointStatusDto status = Status("CLIENT02", true);
    var row = new EndpointRowViewModel(status);

    Assert(row.ComputerName == "CLIENT02", "Dashboard yanlış bilgisayar adını kullanıyor.");
    Assert(row.DataSourceText.StartsWith("CLIENT02 Agent telemetrisi", StringComparison.Ordinal),
        "Dashboard veri kaynağını seçilen Agent olarak göstermiyor.");
    Assert(row.HealthStatusText == "Bekleniyor", "Olmayan sağlık puanı gerçekmiş gibi gösteriliyor.");
    return Task.CompletedTask;
}

static Task EndpointDashboardMapsMetricStates()
{
    EndpointStatusDto status = StatusWithMetrics("CLIENT01", cpu: 92, memory: 76, disk: 61);
    var row = new EndpointRowViewModel(status);

    Assert(row.CpuStatusText == "Kritik", "Kritik CPU durumu eşlenemedi.");
    Assert(row.MemoryStatusText == "Yüksek", "Yüksek RAM durumu eşlenemedi.");
    Assert(row.DiskStatusText == "Dikkat", "Disk dikkat durumu eşlenemedi.");
    Assert(row.CpuValue == 92 && row.MemoryValue == 76 && row.DiskValue == 61,
        "Dashboard ilerleme değerleri telemetriyle eşleşmiyor.");
    return Task.CompletedTask;
}

static Task EndpointDashboardMapsExtendedTelemetry()
{
    EndpointStatusDto status = StatusWithExtendedTelemetry("CLIENT02");
    var row = new EndpointRowViewModel(status);

    Assert(row.ProcessorModel == "Test Processor", "CPU modeli gösterilmiyor.");
    Assert(row.ProcessorCoreText == "4 fiziksel · 8 mantıksal", "Çekirdek bilgisi gösterilmiyor.");
    Assert(row.MemoryCapacityText == "16 GB", "RAM kapasitesi gösterilmiyor.");
    Assert(row.DiskCapacityText == "256 GB", "Disk kapasitesi gösterilmiyor.");
    Assert(row.UptimeText == "2 gün 3 saat", "Uptime gösterilmiyor.");
    Assert(row.DnsServersText == "10.10.10.10", "DNS adresi gösterilmiyor.");
    Assert(row.GatewayStatusText.Contains("1,5", StringComparison.Ordinal) ||
           row.GatewayStatusText.Contains("1.5", StringComparison.Ordinal),
        "Gateway gecikmesi gösterilmiyor.");
    return Task.CompletedTask;
}

static async Task RemoteApplicationShellInitializes()
{
    var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var thread = new Thread(() =>
    {
        try
        {
            var application = new BilgisayarSaglikKontrol.Admin.Wpf.App();
            application.InitializeComponent();
            var row = new EndpointRowViewModel(StatusWithExtendedTelemetry("CLIENT01"));
            var remoteViewModel = new RemoteMainViewModel(row);
            var window = new BilgisayarSaglikKontrol.Wpf.MainWindow
            {
                DataContext = remoteViewModel
            };
            remoteViewModel.CloseRequested = window.Close;
            window.ApplyTemplate();
            window.Show();
            window.UpdateLayout();
            if (!window.IsVisible)
            {
                throw new InvalidOperationException("Endpoint dashboard görünür duruma gelmedi.");
            }

            if (FindVisualChild<BilgisayarSaglikKontrol.Wpf.Views.DashboardView>(window) is null)
            {
                throw new InvalidOperationException("Ana uygulamanın gerçek DashboardView bileşeni yüklenmedi.");
            }

            remoteViewModel.NavigateCommand.Execute(remoteViewModel.NavigationItems[1]);
            window.UpdateLayout();
            Assert(FindVisualChild<BilgisayarSaglikKontrol.Wpf.Views.SystemInfoView>(window) is not null,
                "Gerçek SystemInfoView yüklenmedi.");
            remoteViewModel.NavigateCommand.Execute(remoteViewModel.NavigationItems[2]);
            window.UpdateLayout();
            Assert(FindVisualChild<BilgisayarSaglikKontrol.Wpf.Views.DiskView>(window) is not null,
                "Gerçek DiskView yüklenmedi.");
            remoteViewModel.NavigateCommand.Execute(remoteViewModel.NavigationItems[3]);
            window.UpdateLayout();
            Assert(FindVisualChild<BilgisayarSaglikKontrol.Wpf.Views.MemoryView>(window) is not null,
                "Gerçek MemoryView yüklenmedi.");
            remoteViewModel.NavigateCommand.Execute(remoteViewModel.NavigationItems[4]);
            window.UpdateLayout();
            Assert(FindVisualChild<BilgisayarSaglikKontrol.Wpf.Views.NetworkView>(window) is not null,
                "Gerçek NetworkView yüklenmedi.");
            window.Close();
            application.Shutdown();
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();

    await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
}

static T? FindVisualChild<T>(System.Windows.DependencyObject parent)
    where T : System.Windows.DependencyObject
{
    for (int index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); index++)
    {
        System.Windows.DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, index);
        if (child is T match)
        {
            return match;
        }

        T? descendant = FindVisualChild<T>(child);
        if (descendant is not null)
        {
            return descendant;
        }
    }

    return null;
}

static async Task FailurePreservesLastKnownData()
{
    var apiClient = new SequenceApiClient([Status("CLIENT01", true)]);
    using var viewModel = new MainViewModel(apiClient, TimeSpan.FromSeconds(30));

    await viewModel.RefreshAsync(CancellationToken.None);
    apiClient.Fail = true;
    await viewModel.RefreshAsync(CancellationToken.None);

    Assert(viewModel.Endpoints.Count == 1, "Hata sırasında son veri silindi.");
    Assert(viewModel.StatusMessage.Contains("Son bilinen", StringComparison.Ordinal),
        "Bağlantı hatası kullanıcıya açıklanmadı.");
}

static Task ConfigurationUsesSafeBounds()
{
    string tempFile = Path.Combine(Path.GetTempPath(), $"pc-health-admin-{Guid.NewGuid():N}.json");
    try
    {
        File.WriteAllText(tempFile, """
            {
              "Server": { "BaseUrl": "file:///unsafe", "RequestTimeoutSeconds": 999 },
              "Dashboard": { "RefreshIntervalSeconds": 1 }
            }
            """);
        AdminSettings settings = AdminSettings.Load(tempFile);
        Assert(settings.ServerBaseUri.Scheme == Uri.UriSchemeHttp, "Güvensiz URI şeması kabul edildi.");
        Assert(settings.RequestTimeoutSeconds == 60, "Timeout üst sınırı uygulanmadı.");
        Assert(settings.RefreshIntervalSeconds == 1, "Refresh alt sınırı uygulanmadı.");
    }
    finally
    {
        if (File.Exists(tempFile))
        {
            File.Delete(tempFile);
        }
    }

    return Task.CompletedTask;
}

static Task RemotePagesUseApplicationViews()
{
    var remote = new RemoteMainViewModel(new EndpointRowViewModel(StatusWithExtendedTelemetry("CLIENT01")));
    Assert(remote.NavigationItems[1].ViewModel is RemoteSystemInfoViewModel, "Bilgisayar Bilgileri uzak telemetriye bağlı değil.");
    Assert(remote.NavigationItems[2].ViewModel is RemoteDiskViewModel, "Disk sayfası uzak telemetriye bağlı değil.");
    Assert(remote.NavigationItems[3].ViewModel is RemoteMemoryViewModel, "RAM sayfası uzak telemetriye bağlı değil.");
    Assert(remote.NavigationItems[4].ViewModel is RemoteNetworkViewModel, "Ağ sayfası uzak telemetriye bağlı değil.");

    var memory = (RemoteMemoryViewModel)remote.NavigationItems[3].ViewModel;
    Assert(memory.TotalMemory == "16,0 GB" || memory.TotalMemory == "16.0 GB", "RAM kapasitesi uzak sayfaya aktarılmadı.");
    var disk = (RemoteDiskViewModel)remote.NavigationItems[2].ViewModel;
    Assert(disk.Disks.Count == 1, "Sistem diski uzak sayfaya aktarılmadı.");
    remote.UpdateEndpoint(new EndpointRowViewModel(StatusWithMetrics("CLIENT01", 88, 77, 66)));
    Assert(remote.Dashboard.CpuUsage == 88, "Yeni canlı CPU örneği açık ekrana aktarılmadı.");
    Assert(memory.UsagePercentage == 77, "Yeni canlı RAM örneği açık sayfaya aktarılmadı.");
    return Task.CompletedTask;
}

static Task ConfigurationUsesProcessOverrides()
{
    string? originalServer = Environment.GetEnvironmentVariable(
        AdminSettings.ServerBaseUrlEnvironmentVariable);
    string? originalRefresh = Environment.GetEnvironmentVariable(
        AdminSettings.RefreshIntervalEnvironmentVariable);
    string tempFile = Path.Combine(Path.GetTempPath(), $"pc-health-admin-{Guid.NewGuid():N}.json");

    try
    {
        File.WriteAllText(tempFile, """
            {
              "Server": { "BaseUrl": "http://10.10.10.10:5080", "RequestTimeoutSeconds": 10 },
              "Dashboard": { "RefreshIntervalSeconds": 30 }
            }
            """);
        Environment.SetEnvironmentVariable(
            AdminSettings.ServerBaseUrlEnvironmentVariable,
            "http://127.0.0.1:5080");
        Environment.SetEnvironmentVariable(
            AdminSettings.RefreshIntervalEnvironmentVariable,
            "1");

        AdminSettings settings = AdminSettings.Load(tempFile);
        Assert(settings.ServerBaseUri == new Uri("http://127.0.0.1:5080/"),
            "Yerel server adresi process ayarından okunmadı.");
        Assert(settings.RefreshIntervalSeconds == 1,
            "Yerel yenileme aralığı process ayarından okunmadı.");
    }
    finally
    {
        Environment.SetEnvironmentVariable(
            AdminSettings.ServerBaseUrlEnvironmentVariable,
            originalServer);
        Environment.SetEnvironmentVariable(
            AdminSettings.RefreshIntervalEnvironmentVariable,
            originalRefresh);
        if (File.Exists(tempFile))
        {
            File.Delete(tempFile);
        }
    }

    return Task.CompletedTask;
}

static EndpointStatusDto Status(string computerName, bool online) => new(
    new EndpointTelemetrySnapshot(
        computerName,
        null,
        "canerlab.local",
        "192.0.2.1",
        "Windows",
        "Test",
        "Virtual Machine",
        DateTimeOffset.UtcNow,
        null,
        null,
        10,
        60,
        25,
        true,
        null,
        null,
        null),
    DateTimeOffset.UtcNow,
    online);

static EndpointStatusDto StatusWithMetrics(
    string computerName,
    double cpu,
    double memory,
    double disk) => new(
    new EndpointTelemetrySnapshot(
        computerName,
        "CANERLAB\\user",
        "canerlab.local",
        "192.0.2.1",
        "Windows",
        "Test",
        "Virtual Machine",
        DateTimeOffset.UtcNow,
        null,
        null,
        cpu,
        memory,
        disk,
        true,
        null,
        null,
        null),
    DateTimeOffset.UtcNow,
    true);

static EndpointStatusDto StatusWithExtendedTelemetry(string computerName) => new(
    new EndpointTelemetrySnapshot(
        computerName,
        "CANERLAB\\user",
        "canerlab.local",
        "10.10.10.120",
        "Windows",
        "Microsoft Corporation",
        "Virtual Machine",
        DateTimeOffset.UtcNow,
        null,
        null,
        10,
        60,
        25,
        true,
        null,
        null,
        null,
        ProcessorModel: "Test Processor",
        PhysicalCoreCount: 4,
        LogicalProcessorCount: 8,
        MemoryTotalBytes: 16UL * 1024 * 1024 * 1024,
        MemoryUsedBytes: 10UL * 1024 * 1024 * 1024,
        MemoryAvailableBytes: 6UL * 1024 * 1024 * 1024,
        SystemDiskTotalBytes: 256L * 1024 * 1024 * 1024,
        SystemDiskUsedBytes: 128L * 1024 * 1024 * 1024,
        SystemDiskFreeBytes: 128L * 1024 * 1024 * 1024,
        Uptime: TimeSpan.FromHours(51),
        LastBootTimeUtc: DateTimeOffset.UtcNow.AddHours(-51),
        DnsServers: ["10.10.10.10"],
        DefaultGateway: "10.10.10.1",
        DnsAvailable: true,
        GatewayAvailable: true,
        GatewayPingMilliseconds: 1.5,
        InternetCheckTarget: "http://www.msftconnecttest.com/connecttest.txt"),
    DateTimeOffset.UtcNow,
    true);

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

sealed class JsonHandler(string json) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
}

sealed class StaticApiClient(IReadOnlyList<EndpointStatusDto> statuses) : IEndpointApiClient
{
    public Task<IReadOnlyList<EndpointStatusDto>> GetEndpointsAsync(
        CancellationToken cancellationToken = default) => Task.FromResult(statuses);
}

sealed class SequenceApiClient(IReadOnlyList<EndpointStatusDto> statuses) : IEndpointApiClient
{
    public bool Fail { get; set; }

    public Task<IReadOnlyList<EndpointStatusDto>> GetEndpointsAsync(
        CancellationToken cancellationToken = default) => Fail
        ? Task.FromException<IReadOnlyList<EndpointStatusDto>>(new HttpRequestException("Simulated failure"))
        : Task.FromResult(statuses);
}
