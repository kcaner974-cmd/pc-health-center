using System.Net.Http.Json;
using BilgisayarSaglikKontrol.Contracts;
using Microsoft.Extensions.Options;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public sealed class HttpEndpointTelemetrySender(
    HttpClient httpClient,
    IOptions<ServerOptions> options,
    ILogger<HttpEndpointTelemetrySender> logger) : IEndpointTelemetrySender
{
    public async Task<TelemetrySendResult> SendAsync(
        EndpointTelemetrySnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        string configuredBaseUrl = options.Value.BaseUrl.Trim();
        if (configuredBaseUrl.Length == 0)
        {
            return new TelemetrySendResult(TelemetrySendOutcome.Skipped);
        }

        if (!TryCreateTelemetryUri(configuredBaseUrl, out Uri? telemetryUri))
        {
            logger.LogWarning("Server BaseUrl is invalid or does not use HTTP/HTTPS; telemetry send was skipped.");
            return new TelemetrySendResult(TelemetrySendOutcome.Skipped);
        }

        try
        {
            using HttpResponseMessage response = await httpClient
                .PostAsJsonAsync(telemetryUri, snapshot, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return new TelemetrySendResult(
                    TelemetrySendOutcome.Sent,
                    (int)response.StatusCode);
            }

            logger.LogWarning(
                "Telemetry server returned HTTP {StatusCode}; the agent will retry next cycle.",
                (int)response.StatusCode);
            return new TelemetrySendResult(
                TelemetrySendOutcome.Failed,
                (int)response.StatusCode);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(
                "Telemetry server is unavailable; the agent will retry next cycle. {Reason}",
                exception.Message);
            return new TelemetrySendResult(TelemetrySendOutcome.Failed);
        }
    }

    private static bool TryCreateTelemetryUri(string baseUrl, out Uri? telemetryUri)
    {
        telemetryUri = null;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? baseUri) ||
            (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        telemetryUri = new Uri(baseUri, "/api/telemetry");
        return true;
    }
}
