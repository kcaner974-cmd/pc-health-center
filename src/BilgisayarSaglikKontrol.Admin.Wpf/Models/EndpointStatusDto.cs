using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Admin.Wpf.Models;

public sealed record EndpointStatusDto(
    EndpointTelemetrySnapshot Telemetry,
    DateTimeOffset LastSeenUtc,
    bool Online);
