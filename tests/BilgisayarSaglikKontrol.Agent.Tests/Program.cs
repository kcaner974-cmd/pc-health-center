using BilgisayarSaglikKontrol.Agent;
using BilgisayarSaglikKontrol.Agent.Telemetry;
using BilgisayarSaglikKontrol.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Drive telemetry survives serialization and failures are isolated", DriveCollection),
    ("Collector snapshot oluşturuyor", CollectorCreatesSnapshot),
    ("ComputerName boş değil", ComputerNameIsNotEmpty),
    ("Genişletilmiş donanım ve ağ telemetrisi aktarılıyor", ExtendedTelemetryIsMapped),
    ("Interval configuration okunuyor", IntervalConfigurationIsRead),
    ("Worker cancellation ile kapanıyor", WorkerStopsOnCancellation),
    ("Tek metric hatası snapshot'ı durdurmuyor", MetricFailureIsIsolated)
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

static async Task DriveCollection()
{
    var snapshot = await CreateCollector(new FakeMetricProvider()).CollectAsync();
    var json = System.Text.Json.JsonSerializer.Serialize(snapshot);
    var roundTrip = System.Text.Json.JsonSerializer.Deserialize<EndpointTelemetrySnapshot>(json)!;
    Assert(roundTrip.Drives?.Count == 2 && roundTrip.Drives[1].Name == "D:", "Two drives must survive serialization.");
    var failed = await CreateCollector(new FakeMetricProvider(failDrives: true)).CollectAsync();
    Assert(failed.Drives is null && failed.MemoryTotalBytes > 0 && failed.SystemDiskTotalBytes > 0,
        "Drive enumeration failure must preserve other telemetry.");
}

static async Task ExtendedTelemetryIsMapped()
{
    var collector = CreateCollector(new FakeMetricProvider());
    EndpointTelemetrySnapshot snapshot = await collector.CollectAsync();

    Assert(snapshot.ProcessorModel == "Test CPU", "CPU modeli aktarılmadı.");
    Assert(snapshot.PhysicalCoreCount == 4 && snapshot.LogicalProcessorCount == 8,
        "CPU çekirdek bilgileri aktarılmadı.");
    Assert(snapshot.MemoryTotalBytes == 16UL * 1024 * 1024 * 1024, "RAM kapasitesi aktarılmadı.");
    Assert(snapshot.SystemDiskTotalBytes == 256L * 1024 * 1024 * 1024, "Disk kapasitesi aktarılmadı.");
    Assert(snapshot.Uptime == TimeSpan.FromHours(12), "Uptime aktarılmadı.");
    Assert(snapshot.DefaultGateway == "192.0.2.254", "Gateway aktarılmadı.");
    Assert(snapshot.DnsServers?.SequenceEqual(["192.0.2.53"]) == true, "DNS sunucuları aktarılmadı.");
    Assert(snapshot.DnsAvailable == true && snapshot.GatewayAvailable == true,
        "Ağ doğrulama sonuçları aktarılmadı.");
    Assert(snapshot.InternetCheckTarget == "http://probe.test/connecttest.txt",
        "Gerçek internet kontrol hedefi aktarılmadı.");
}

Console.WriteLine($"TOTAL={tests.Length} PASSED={passed} FAILED={tests.Length - passed}");
return passed == tests.Length ? 0 : 1;

static async Task CollectorCreatesSnapshot()
{
    var collector = CreateCollector(new FakeMetricProvider());
    EndpointTelemetrySnapshot snapshot = await collector.CollectAsync();

    Assert(snapshot.ComputerName == "CLIENT01", "Beklenen bilgisayar adı gelmedi.");
    Assert(snapshot.CpuUsagePercent == 18D, "CPU metriği snapshot'a aktarılmadı.");
    Assert(snapshot.MemoryUsagePercent == 64D, "RAM metriği snapshot'a aktarılmadı.");
    Assert(snapshot.SystemDiskUsagePercent == 73D, "Disk metriği snapshot'a aktarılmadı.");
    Assert(snapshot.InternetAvailable == true, "Bağlantı metriği snapshot'a aktarılmadı.");
    Assert(snapshot.TimestampUtc.Offset == TimeSpan.Zero, "Timestamp UTC olmalı.");
}

static async Task ComputerNameIsNotEmpty()
{
    var collector = CreateCollector(new FakeMetricProvider());
    EndpointTelemetrySnapshot snapshot = await collector.CollectAsync();
    Assert(!string.IsNullOrWhiteSpace(snapshot.ComputerName), "ComputerName boş olamaz.");
}

static Task IntervalConfigurationIsRead()
{
    IConfiguration configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Agent:CollectionIntervalSeconds"] = "45"
        })
        .Build();

    var options = new AgentOptions();
    configuration.GetSection(AgentOptions.SectionName).Bind(options);
    Assert(options.CollectionIntervalSeconds == 45, "Agent interval configuration okunamadı.");
    return Task.CompletedTask;
}

static async Task WorkerStopsOnCancellation()
{
    var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var collector = new SignalingCollector(completion);
    var worker = new AgentWorker(
        collector,
        new NoOpTelemetrySender(),
        Options.Create(new AgentOptions { CollectionIntervalSeconds = 30 }),
        NullLogger<AgentWorker>.Instance);

    await worker.StartAsync(CancellationToken.None);
    await completion.Task.WaitAsync(TimeSpan.FromSeconds(2));

    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
    await worker.StopAsync(timeout.Token);
    Assert(collector.CollectionCount >= 1, "Worker telemetry toplamadan kapandı.");
}

static async Task MetricFailureIsIsolated()
{
    var collector = CreateCollector(new FakeMetricProvider(failCpu: true));
    EndpointTelemetrySnapshot snapshot = await collector.CollectAsync();

    Assert(snapshot.CpuUsagePercent is null, "Hatalı metric null olmalı.");
    Assert(snapshot.MemoryUsagePercent == 64D, "Diğer metricler toplanmaya devam etmeli.");
    Assert(snapshot.SystemDiskUsagePercent == 73D, "Disk metriği korunmalı.");
}

static EndpointTelemetryCollector CreateCollector(IEndpointMetricProvider metricProvider) =>
    new(
        new FakeIdentityProvider(),
        metricProvider,
        NullLogger<EndpointTelemetryCollector>.Instance);

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

sealed class NoOpTelemetrySender : IEndpointTelemetrySender
{
    public Task<TelemetrySendResult> SendAsync(
        EndpointTelemetrySnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new TelemetrySendResult(TelemetrySendOutcome.Skipped));
}

sealed class FakeIdentityProvider : IComputerIdentityProvider
{
    public Task<ComputerIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new ComputerIdentity(
            "CLIENT01",
            "test-user",
            "WORKGROUP",
            "192.0.2.10",
            "Windows",
            "Test Manufacturer",
            "Test Model"));
}

sealed class FakeMetricProvider(bool failCpu = false, bool failDrives = false) : IEndpointMetricProvider
{
    public Task<IReadOnlyList<EndpointDriveSnapshot>?> ReadDrivesAsync(CancellationToken cancellationToken = default) =>
        failDrives ? Task.FromException<IReadOnlyList<EndpointDriveSnapshot>?>(new IOException("Unavailable"))
        : Task.FromResult<IReadOnlyList<EndpointDriveSnapshot>?>([
            new("C:", "System", "NTFS", true, 1000, 600, 400, 60),
            new("D:", "Data", "NTFS", false, 2000, 500, 1500, 25)]);
    public Task<ProcessorMetrics?> ReadProcessorAsync(CancellationToken cancellationToken = default) =>
        failCpu
            ? Task.FromException<ProcessorMetrics?>(new InvalidOperationException("Simulated CPU failure"))
            : Task.FromResult<ProcessorMetrics?>(new ProcessorMetrics("Test CPU", 4, 8, 18D));

    public Task<MemoryMetrics?> ReadMemoryAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<MemoryMetrics?>(new MemoryMetrics(
            16UL * 1024 * 1024 * 1024,
            10UL * 1024 * 1024 * 1024,
            6UL * 1024 * 1024 * 1024,
            64D));

    public Task<DiskMetrics?> ReadSystemDiskAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<DiskMetrics?>(new DiskMetrics(
            256L * 1024 * 1024 * 1024,
            187L * 1024 * 1024 * 1024,
            69L * 1024 * 1024 * 1024,
            73D));

    public Task<RuntimeMetrics?> ReadRuntimeAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<RuntimeMetrics?>(new RuntimeMetrics(
            TimeSpan.FromHours(12),
            DateTimeOffset.UtcNow.AddHours(-12)));

    public Task<NetworkConnectivityMetrics?> ReadNetworkConnectivityAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<NetworkConnectivityMetrics?>(new NetworkConnectivityMetrics(
            true,
            ["192.0.2.53"],
            "192.0.2.254",
            true,
            true,
            1.5,
            "http://probe.test/connecttest.txt"));
}

sealed class SignalingCollector(TaskCompletionSource completion) : IEndpointTelemetryCollector
{
    public int CollectionCount { get; private set; }

    public Task<EndpointTelemetrySnapshot> CollectAsync(CancellationToken cancellationToken = default)
    {
        CollectionCount++;
        completion.TrySetResult();
        return Task.FromResult(new EndpointTelemetrySnapshot(
            "CLIENT01",
            null,
            null,
            null,
            null,
            null,
            null,
            DateTimeOffset.UtcNow,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null));
    }
}
