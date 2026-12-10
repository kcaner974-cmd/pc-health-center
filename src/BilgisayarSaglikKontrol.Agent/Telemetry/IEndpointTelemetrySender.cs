using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public enum TelemetrySendOutcome
{
    Sent,
    Skipped,
    Failed
}

public readonly record struct TelemetrySendResult(
    TelemetrySendOutcome Outcome,
    int? StatusCode = null);

public interface IEndpointTelemetrySender
{
    Task<TelemetrySendResult> SendAsync(
        EndpointTelemetrySnapshot snapshot,
        CancellationToken cancellationToken = default);
}
