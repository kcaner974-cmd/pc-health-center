using System.Net.Http.Json;
using BilgisayarSaglikKontrol.Contracts;

string baseUrl = Environment.GetEnvironmentVariable("PCHEALTH_SIMULATOR_BASEURL") ?? "http://127.0.0.1:5080";
int intervalSeconds = int.TryParse(Environment.GetEnvironmentVariable("PCHEALTH_SIMULATOR_INTERVAL_SECONDS"), out int configuredInterval)
    ? Math.Clamp(configuredInterval, 1, 300)
    : 5;

if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? baseUri) ||
    (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
{
    Console.Error.WriteLine("PCHEALTH_SIMULATOR_BASEURL geçerli bir HTTP/HTTPS adresi olmalı.");
    return 2;
}

using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
Uri telemetryUri = new(baseUri, "/api/telemetry");
int tick = 0;
Console.WriteLine($"Telemetry simulator started: {telemetryUri}");

while (true)
{
    tick++;
    foreach (EndpointTelemetrySnapshot snapshot in CreateSnapshots(tick))
    {
        try
        {
            using HttpResponseMessage response = await client.PostAsJsonAsync(telemetryUri, snapshot);
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} | {snapshot.ComputerName} | HTTP {(int)response.StatusCode}");
        }
        catch (HttpRequestException exception)
        {
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} | {snapshot.ComputerName} | server unavailable: {exception.Message}");
        }
    }

    await Task.Delay(TimeSpan.FromSeconds(intervalSeconds));
}

static IEnumerable<EndpointTelemetrySnapshot> CreateSnapshots(int tick)
{
    yield return Create("CLIENT01", 91, "İyi", 26 + tick % 8, 54 + tick % 6, 48, "10.10.10.101", "Intel(R) Core(TM) i5-10500 CPU", 16, 256, 0);
    yield return Create("CLIENT02", 67, "Dikkat", 83 + tick % 8, 76 + tick % 5, 88, "10.10.10.102", "Intel(R) Core(TM) i5-8500 CPU", 8, 128, 2);
}

static EndpointTelemetrySnapshot Create(string computerName, int score, string status, double cpu, double ram, double disk, string ip, string processor, int memoryGb, int diskGb, int warnings)
{
    ulong totalMemory = (ulong)memoryGb * 1024UL * 1024UL * 1024UL;
    long totalDisk = (long)diskGb * 1024L * 1024L * 1024L;
    return new EndpointTelemetrySnapshot(
        computerName, "CANERLAB\\simulated.user", "canerlab.local", ip,
        "Windows 11 Pro (simulated)", "Microsoft Corporation", "Virtual Machine (simulated)",
        DateTimeOffset.UtcNow, score, status, cpu, ram, disk, true, warnings, 0, warnings,
        processor, 4, 8, totalMemory, (ulong)(totalMemory * ram / 100D), (ulong)(totalMemory * (100D - ram) / 100D),
        totalDisk, (long)(totalDisk * disk / 100D), (long)(totalDisk * (100D - disk) / 100D),
        TimeSpan.FromDays(3.04), DateTimeOffset.UtcNow.AddDays(-3.04), ["10.10.10.10"], "10.10.10.1", true, true, 1.2,
        "http://www.msftconnecttest.com/connecttest.txt");
}
