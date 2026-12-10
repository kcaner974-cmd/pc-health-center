using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Server;

public interface IEndpointTelemetryValidator
{
    IReadOnlyDictionary<string, string[]> Validate(EndpointTelemetrySnapshot snapshot);
}
