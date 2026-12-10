using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Server;

public sealed class EndpointTelemetryValidator : IEndpointTelemetryValidator
{
    public IReadOnlyDictionary<string, string[]> Validate(EndpointTelemetrySnapshot snapshot)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(snapshot.ComputerName))
        {
            errors[nameof(snapshot.ComputerName)] = ["ComputerName is required."];
        }

        if (snapshot.TimestampUtc == default)
        {
            errors[nameof(snapshot.TimestampUtc)] = ["TimestampUtc must be a valid timestamp."];
        }

        ValidatePercentage(errors, nameof(snapshot.CpuUsagePercent), snapshot.CpuUsagePercent);
        ValidatePercentage(errors, nameof(snapshot.MemoryUsagePercent), snapshot.MemoryUsagePercent);
        ValidatePercentage(errors, nameof(snapshot.SystemDiskUsagePercent), snapshot.SystemDiskUsagePercent);

        return errors;
    }

    private static void ValidatePercentage(
        IDictionary<string, string[]> errors,
        string name,
        double? value)
    {
        if (value is not null && (value < 0D || value > 100D || !double.IsFinite(value.Value)))
        {
            errors[name] = [$"{name} must be between 0 and 100."];
        }
    }
}
