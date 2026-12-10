using System.Net;
using System.Net.Http.Json;
using BilgisayarSaglikKontrol.Agent;
using BilgisayarSaglikKontrol.Agent.Telemetry;
using BilgisayarSaglikKontrol.Contracts;
using BilgisayarSaglikKontrol.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

var tests = new (string Name, Func<Task> Run)[]
{
    ("Valid telemetry POST succeeds", ValidPostSucceeds),
    ("Empty ComputerName returns 400", EmptyComputerNameIsRejected),
    ("Malformed JSON and invalid percentage are rejected", InvalidPayloadIsRejected),
    ("Posted CLIENT01 appears in endpoint list", PostedClientAppearsInList),
    ("Extended telemetry survives API round trip", ExtendedTelemetryRoundTrips),
    ("Second CLIENT01 snapshot replaces first", SecondPostReplacesFirst),
    ("Unknown client returns 404", UnknownClientReturnsNotFound),
    ("LastSeenUtc is set by server", LastSeenIsServerTime),
    ("Online threshold is computed correctly", OnlineThresholdIsComputed),
    ("Unavailable server does not throw from sender", UnavailableServerDoesNotThrow),
    ("Empty BaseUrl safely skips send", EmptyBaseUrlSkipsSend)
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

static async Task ValidPostSucceeds()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    using HttpResponseMessage response = await client.PostAsJsonAsync("/api/telemetry", Snapshot());
    Assert(response.StatusCode == HttpStatusCode.Accepted, "Valid telemetry 202 Accepted dönmeli.");
}

static async Task EmptyComputerNameIsRejected()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    using HttpResponseMessage response = await client.PostAsJsonAsync(
        "/api/telemetry",
        Snapshot() with { ComputerName = " " });
    Assert(response.StatusCode == HttpStatusCode.BadRequest, "Boş ComputerName 400 dönmeli.");
}

static async Task InvalidPayloadIsRejected()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;

    using HttpResponseMessage percentageResponse = await client.PostAsJsonAsync(
        "/api/telemetry",
        Snapshot() with { CpuUsagePercent = 101D });
    Assert(percentageResponse.StatusCode == HttpStatusCode.BadRequest, "Geçersiz yüzde 400 dönmeli.");

    using var malformedBody = new StringContent("{", System.Text.Encoding.UTF8, "application/json");
    using HttpResponseMessage malformedResponse = await client.PostAsync("/api/telemetry", malformedBody);
    Assert(malformedResponse.StatusCode == HttpStatusCode.BadRequest, "Malformed JSON 400 dönmeli.");
}

static async Task PostedClientAppearsInList()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    await EnsureSuccessAsync(await client.PostAsJsonAsync("/api/telemetry", Snapshot()));

    EndpointStatusRecord[]? endpoints = await client.GetFromJsonAsync<EndpointStatusRecord[]>("/api/endpoints");
    Assert(endpoints?.Any(item => item.Telemetry.ComputerName == "CLIENT01") == true,
        "CLIENT01 endpoint listesinde bulunamadı.");
}

static async Task ExtendedTelemetryRoundTrips()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    EndpointTelemetrySnapshot snapshot = Snapshot() with
    {
        ProcessorModel = "Test CPU",
        PhysicalCoreCount = 4,
        LogicalProcessorCount = 8,
        MemoryTotalBytes = 16UL * 1024 * 1024 * 1024,
        SystemDiskTotalBytes = 256L * 1024 * 1024 * 1024,
        Uptime = TimeSpan.FromHours(51),
        LastBootTimeUtc = DateTimeOffset.UtcNow.AddHours(-51),
        DnsServers = ["10.10.10.10"],
        DefaultGateway = "10.10.10.1",
        DnsAvailable = true,
        GatewayAvailable = true,
        GatewayPingMilliseconds = 1.5,
        InternetCheckTarget = "http://www.msftconnecttest.com/connecttest.txt"
    };

    await EnsureSuccessAsync(await client.PostAsJsonAsync("/api/telemetry", snapshot));
    EndpointStatusRecord? endpoint = await client.GetFromJsonAsync<EndpointStatusRecord>(
        "/api/endpoints/CLIENT01");

    Assert(endpoint?.Telemetry.ProcessorModel == "Test CPU", "CPU modeli API turunda kayboldu.");
    Assert(endpoint?.Telemetry.MemoryTotalBytes == 16UL * 1024 * 1024 * 1024,
        "RAM kapasitesi API turunda kayboldu.");
    Assert(endpoint?.Telemetry.DnsServers?.Single() == "10.10.10.10",
        "DNS bilgisi API turunda kayboldu.");
}

static async Task SecondPostReplacesFirst()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    await EnsureSuccessAsync(await client.PostAsJsonAsync(
        "/api/telemetry",
        Snapshot() with { CpuUsagePercent = 10D }));
    await EnsureSuccessAsync(await client.PostAsJsonAsync(
        "/api/telemetry",
        Snapshot() with { CpuUsagePercent = 75D }));

    EndpointStatusRecord? endpoint = await client.GetFromJsonAsync<EndpointStatusRecord>(
        "/api/endpoints/CLIENT01");
    Assert(endpoint?.Telemetry.CpuUsagePercent == 75D, "İkinci snapshot eskisini değiştirmedi.");
}

static async Task UnknownClientReturnsNotFound()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    using HttpResponseMessage response = await client.GetAsync("/api/endpoints/UNKNOWN");
    Assert(response.StatusCode == HttpStatusCode.NotFound, "Bilinmeyen client 404 dönmeli.");
}

static async Task LastSeenIsServerTime()
{
    await using TestApiHost host = await TestApiHost.StartAsync();
    HttpClient client = host.Client;
    DateTimeOffset before = DateTimeOffset.UtcNow;
    using HttpResponseMessage response = await client.PostAsJsonAsync("/api/telemetry", Snapshot());
    EndpointStatusRecord? status = await response.Content.ReadFromJsonAsync<EndpointStatusRecord>();
    DateTimeOffset after = DateTimeOffset.UtcNow;

    EndpointStatusRecord actual = status ??
        throw new InvalidOperationException("Server status cevabı dönmedi.");
    Assert(actual.LastSeenUtc >= before && actual.LastSeenUtc <= after,
        "LastSeenUtc server receive time aralığında değil.");
    Assert(actual.LastSeenUtc != actual.Telemetry.TimestampUtc,
        "Agent timestamp ile server LastSeen birbirinden ayrı olmalı.");
}

static Task OnlineThresholdIsComputed()
{
    var clock = new MutableTimeProvider(new DateTimeOffset(2026, 8, 31, 12, 0, 0, TimeSpan.Zero));
    var registry = new InMemoryEndpointRegistry(
        clock,
        Options.Create(new EndpointStatusOptions { OfflineAfterSeconds = 90 }));

    EndpointStatusRecord initial = registry.Upsert(Snapshot());
    Assert(initial.Online, "Yeni telemetry online olmalı.");

    clock.Advance(TimeSpan.FromSeconds(91));
    if (!registry.TryGet("CLIENT01", out EndpointStatusRecord? expired) || expired is null)
    {
        throw new InvalidOperationException("Endpoint registry kaydı bulunamadı.");
    }

    Assert(!expired.Online, "90 saniyeyi aşan endpoint offline olmalı.");
    return Task.CompletedTask;
}

static async Task UnavailableServerDoesNotThrow()
{
    using var httpClient = new HttpClient(new ThrowingHandler());
    var sender = new HttpEndpointTelemetrySender(
        httpClient,
        Options.Create(new ServerOptions { BaseUrl = "http://127.0.0.1:1", RequestTimeoutSeconds = 1 }),
        NullLogger<HttpEndpointTelemetrySender>.Instance);

    TelemetrySendResult result = await sender.SendAsync(Snapshot());
    Assert(result.Outcome == TelemetrySendOutcome.Failed,
        "Kapalı server sender tarafından Failed olarak izole edilmeli.");
}

static async Task EmptyBaseUrlSkipsSend()
{
    using var httpClient = new HttpClient(new ThrowingHandler());
    var sender = new HttpEndpointTelemetrySender(
        httpClient,
        Options.Create(new ServerOptions { BaseUrl = string.Empty }),
        NullLogger<HttpEndpointTelemetrySender>.Instance);

    TelemetrySendResult result = await sender.SendAsync(Snapshot());
    Assert(result.Outcome == TelemetrySendOutcome.Skipped,
        "Boş BaseUrl HTTP çağrısı yapmadan skip edilmeli.");
}

static EndpointTelemetrySnapshot Snapshot() => new(
    "CLIENT01",
    "test-user",
    "WORKGROUP",
    "192.0.2.10",
    "Windows 11",
    "Test Manufacturer",
    "Test Model",
    DateTimeOffset.UtcNow.AddMinutes(-1),
    82,
    "Good",
    18D,
    64D,
    73D,
    true,
    1,
    0,
    1);

static async Task EnsureSuccessAsync(HttpResponseMessage response)
{
    using (response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Beklenmeyen HTTP status: {(int)response.StatusCode}");
        }

        await Task.CompletedTask;
    }
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;

    public void Advance(TimeSpan duration) => utcNow += duration;
}

sealed class ThrowingHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) =>
        Task.FromException<HttpResponseMessage>(new HttpRequestException("Simulated unavailable server"));
}

sealed class TestApiHost : IAsyncDisposable
{
    private readonly WebApplication _application;

    private TestApiHost(WebApplication application, HttpClient client)
    {
        _application = application;
        Client = client;
    }

    public HttpClient Client { get; }

    public static async Task<TestApiHost> StartAsync()
    {
        WebApplication application = ServerApplication.Create([]);
        application.Urls.Clear();
        application.Urls.Add("http://127.0.0.1:0");
        await application.StartAsync();

        IServer server = application.Services.GetRequiredService<IServer>();
        string address = server.Features.Get<IServerAddressesFeature>()?.Addresses.Single()
            ?? throw new InvalidOperationException("Test server address bulunamadı.");
        var client = new HttpClient { BaseAddress = new Uri(address) };
        return new TestApiHost(application, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _application.StopAsync();
        await _application.DisposeAsync();
    }
}
