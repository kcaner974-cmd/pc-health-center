using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Server;

public interface IEndpointRegistry
{
    EndpointStatusRecord Upsert(EndpointTelemetrySnapshot snapshot);

    IReadOnlyList<EndpointStatusRecord> GetAll();

    bool TryGet(string computerName, out EndpointStatusRecord? status);
}
