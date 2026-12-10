using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Server;

public sealed record EndpointStatusRecord(
    EndpointTelemetrySnapshot Telemetry,
    DateTimeOffset LastSeenUtc,
    bool Online);
