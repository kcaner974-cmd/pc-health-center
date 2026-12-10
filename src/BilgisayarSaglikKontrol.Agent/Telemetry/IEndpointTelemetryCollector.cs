using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public interface IEndpointTelemetryCollector
{
    Task<EndpointTelemetrySnapshot> CollectAsync(CancellationToken cancellationToken = default);
}
