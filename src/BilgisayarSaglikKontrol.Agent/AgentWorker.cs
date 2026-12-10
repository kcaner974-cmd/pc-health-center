using BilgisayarSaglikKontrol.Agent.Telemetry;
using BilgisayarSaglikKontrol.Contracts;
using Microsoft.Extensions.Options;

namespace BilgisayarSaglikKontrol.Agent;

public sealed class AgentWorker(
    IEndpointTelemetryCollector collector,
    IEndpointTelemetrySender sender,
    IOptions<AgentOptions> options,
    ILogger<AgentWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TimeSpan interval = TimeSpan.FromSeconds(
            Math.Max(1, options.Value.CollectionIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                EndpointTelemetrySnapshot snapshot = await collector
                    .CollectAsync(stoppingToken)
                    .ConfigureAwait(false);

                logger.LogInformation(
                    "{ComputerName} | Health {Health} | CPU {Cpu} | RAM {Ram} | Disk {Disk} | {Connectivity}",
                    snapshot.ComputerName,
                    FormatHealth(snapshot.HealthScore),
                    FormatPercent(snapshot.CpuUsagePercent),
                    FormatPercent(snapshot.MemoryUsagePercent),
                    FormatPercent(snapshot.SystemDiskUsagePercent),
                    FormatConnectivity(snapshot.InternetAvailable));

                TelemetrySendResult sendResult = await sender
                    .SendAsync(snapshot, stoppingToken)
                    .ConfigureAwait(false);

                if (sendResult.Outcome == TelemetrySendOutcome.Sent)
                {
                    logger.LogInformation(
                        "Telemetry sent successfully (HTTP {StatusCode}).",
                        sendResult.StatusCode);
                }
                else if (sendResult.Outcome == TelemetrySendOutcome.Skipped)
                {
                    logger.LogDebug("Telemetry send skipped because Server BaseUrl is not configured.");
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Telemetry collection cycle failed; the agent will retry.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private static string FormatHealth(int? value) => value?.ToString() ?? "N/A";

    private static string FormatPercent(double? value) =>
        value is null ? "N/A" : $"{value.Value:0.#}%";

    private static string FormatConnectivity(bool? value) => value switch
    {
        true => "Online",
        false => "Offline",
        null => "Unknown"
    };
}
