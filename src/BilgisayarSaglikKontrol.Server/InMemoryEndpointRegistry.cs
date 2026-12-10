using System.Collections.Concurrent;
using BilgisayarSaglikKontrol.Contracts;
using Microsoft.Extensions.Options;

namespace BilgisayarSaglikKontrol.Server;

public sealed class InMemoryEndpointRegistry(
    TimeProvider timeProvider,
    IOptions<EndpointStatusOptions> options) : IEndpointRegistry
{
    private readonly ConcurrentDictionary<string, StoredEndpoint> _endpoints =
        new(StringComparer.OrdinalIgnoreCase);

    public EndpointStatusRecord Upsert(EndpointTelemetrySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        DateTimeOffset receivedAt = timeProvider.GetUtcNow();
        var stored = new StoredEndpoint(snapshot, receivedAt);
        _endpoints.AddOrUpdate(snapshot.ComputerName, stored, (_, _) => stored);
        return ToStatus(stored, receivedAt);
    }

    public IReadOnlyList<EndpointStatusRecord> GetAll()
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        return _endpoints.Values
            .Select(endpoint => ToStatus(endpoint, now))
            .OrderBy(endpoint => endpoint.Telemetry.ComputerName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public bool TryGet(string computerName, out EndpointStatusRecord? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(computerName) ||
            !_endpoints.TryGetValue(computerName, out StoredEndpoint? stored))
        {
            return false;
        }

        status = ToStatus(stored, timeProvider.GetUtcNow());
        return true;
    }

    private EndpointStatusRecord ToStatus(StoredEndpoint stored, DateTimeOffset now)
    {
        int seconds = Math.Max(1, options.Value.OfflineAfterSeconds);
        bool online = now - stored.LastSeenUtc <= TimeSpan.FromSeconds(seconds);
        return new EndpointStatusRecord(stored.Telemetry, stored.LastSeenUtc, online);
    }

    private sealed record StoredEndpoint(
        EndpointTelemetrySnapshot Telemetry,
        DateTimeOffset LastSeenUtc);
}
