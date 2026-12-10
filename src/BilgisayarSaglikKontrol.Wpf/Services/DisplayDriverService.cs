using System.Globalization;
using System.Management;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class DisplayDriverService : IDisplayDriverService
{
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(15);
    private readonly object _sync = new();
    private Task<IReadOnlyList<DriverInformation>>? _activeQuery;

    public async Task<IReadOnlyList<DriverInformation>> GetInstalledDriversAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task<IReadOnlyList<DriverInformation>> operation;
        lock (_sync)
        {
            if (_activeQuery is null || _activeQuery.IsCompleted)
            {
                _activeQuery = Task.Run(ReadInstalledDrivers);
            }

            operation = _activeQuery;
        }

        return await operation
            .WaitAsync(QueryTimeout, cancellationToken)
            .ConfigureAwait(false);
    }

    private static IReadOnlyList<DriverInformation> ReadInstalledDrivers()
    {
        var result = new List<DriverInformation>();
        using var searcher = new ManagementObjectSearcher(
            new ManagementScope(@"\\.\root\cimv2"),
            new ObjectQuery(
                "SELECT Name, AdapterCompatibility, DriverVersion, DriverDate, PNPDeviceID, Status FROM Win32_VideoController"));
        using ManagementObjectCollection values = searcher.Get();
        foreach (ManagementBaseObject value in values)
        {
            using (value)
            {
                result.Add(new DriverInformation(
                    ReadString(value, "Name"),
                    ReadString(value, "AdapterCompatibility"),
                    ReadString(value, "DriverVersion"),
                    ReadManagementDate(ReadString(value, "DriverDate")),
                    ReadString(value, "PNPDeviceID"),
                    ReadString(value, "Status")));
            }
        }

        return result;
    }

    private static string? ReadString(
        ManagementBaseObject value,
        string property)
    {
        string? result = Convert.ToString(
            value[property],
            CultureInfo.InvariantCulture)?.Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static DateTimeOffset? ReadManagementDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            return new DateTimeOffset(
                ManagementDateTimeConverter.ToDateTime(value));
        }
        catch
        {
            return null;
        }
    }
}
