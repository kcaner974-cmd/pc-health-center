using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol.Agent.Telemetry;

public sealed class WindowsComputerIdentityProvider : IComputerIdentityProvider
{
    public Task<ComputerIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => Read(cancellationToken), cancellationToken);

    private static ComputerIdentity Read(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string? manufacturer = null;
        string? model = null;
        string? loggedOnUser = null;
        string? domain = TryRead(() => Environment.UserDomainName);

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Manufacturer, Model, Domain, UserName FROM Win32_ComputerSystem");
            using ManagementObjectCollection results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (item)
                {
                    manufacturer = item["Manufacturer"]?.ToString();
                    model = item["Model"]?.ToString();
                    domain = item["Domain"]?.ToString() ?? domain;
                    loggedOnUser = item["UserName"]?.ToString();
                    break;
                }
            }
        }
        catch (ManagementException)
        {
            // Identity remains partial when WMI is unavailable.
        }
        catch (UnauthorizedAccessException)
        {
            // The agent is intentionally able to run without elevation.
        }

        return new ComputerIdentity(
            Environment.MachineName,
            loggedOnUser ??
                WindowsLoggedOnUserReader.Read() ??
                (Environment.UserInteractive ? TryRead(() => Environment.UserName) : null),
            domain,
            GetLocalIpv4Address(),
            RuntimeInformation.OSDescription,
            manufacturer,
            model);
    }

    private static string? GetLocalIpv4Address()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter =>
                    adapter.OperationalStatus == OperationalStatus.Up &&
                    adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                .Select(address => address.Address)
                .FirstOrDefault(address =>
                    address.AddressFamily == AddressFamily.InterNetwork &&
                    !System.Net.IPAddress.IsLoopback(address))
                ?.ToString();
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }

    private static string? TryRead(Func<string> read)
    {
        try
        {
            return read();
        }
        catch
        {
            return null;
        }
    }
}
