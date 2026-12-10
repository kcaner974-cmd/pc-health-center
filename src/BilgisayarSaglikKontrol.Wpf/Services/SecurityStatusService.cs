using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class SecurityStatusService : ISecurityStatusService
{
    private static readonly TimeSpan ComponentTimeout = TimeSpan.FromSeconds(12);

    public async Task<SecurityStatusSnapshot> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        Task<ComponentResult<AntivirusData>> antivirusTask = RunComponentAsync(
            ReadAntivirus,
            "Windows Security Center",
            cancellationToken);
        Task<ComponentResult<FirewallData>> firewallTask = RunComponentAsync(
            ReadFirewall,
            "Windows Güvenlik Duvarı",
            cancellationToken);
        Task<ComponentResult<DefenderData>> defenderTask = RunComponentAsync(
            ReadDefender,
            "Microsoft Defender",
            cancellationToken);

        await Task.WhenAll(antivirusTask, firewallTask, defenderTask)
            .ConfigureAwait(false);
        ComponentResult<AntivirusData> antivirus = await antivirusTask
            .ConfigureAwait(false);
        ComponentResult<FirewallData> firewall = await firewallTask
            .ConfigureAwait(false);
        ComponentResult<DefenderData> defender = await defenderTask
            .ConfigureAwait(false);

        return new SecurityStatusSnapshot(
            antivirus.Value?.Products ?? [],
            antivirus.Value?.Available,
            antivirus.Value?.Health ?? SecurityProviderHealth.Unavailable,
            firewall.Value?.DomainEnabled,
            firewall.Value?.PrivateEnabled,
            firewall.Value?.PublicEnabled,
            defender.Value?.RealtimeProtectionEnabled,
            defender.Value?.AntivirusEnabled,
            defender.Value?.SignatureUpdatedAt,
            null,
            DateTimeOffset.Now,
            JoinErrors(antivirus.Error, antivirus.Value?.Error),
            firewall.Error,
            defender.Error);
    }

    private static AntivirusData ReadAntivirus()
    {
        var products = new List<AntivirusProductInformation>();
        string? wmiError = null;
        try
        {
            using var searcher = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\SecurityCenter2"),
                new ObjectQuery(
                    "SELECT displayName, productState, pathToSignedProductExe, pathToSignedReportingExe, timestamp FROM AntiVirusProduct"));
            using ManagementObjectCollection values = searcher.Get();
            foreach (ManagementBaseObject value in values)
            {
                using (value)
                {
                    products.Add(new AntivirusProductInformation(
                        ReadString(value, "displayName"),
                        ReadUInt32(value, "productState"),
                        ReadString(value, "pathToSignedProductExe"),
                        ReadString(value, "pathToSignedReportingExe"),
                        ReadString(value, "timestamp")));
                }
            }
        }
        catch (Exception exception)
        {
            wmiError = exception.Message;
        }

        SecurityProviderHealth health = SecurityProviderHealth.Unavailable;
        string? healthError = null;
        try
        {
            int result = WscGetSecurityProviderHealth(
                WscSecurityProviderAntivirus,
                out WscSecurityProviderHealth nativeHealth);
            if (result < 0)
            {
                Marshal.ThrowExceptionForHR(result);
            }

            health = nativeHealth switch
            {
                WscSecurityProviderHealth.Good => SecurityProviderHealth.Good,
                WscSecurityProviderHealth.NotMonitored => SecurityProviderHealth.NotMonitored,
                WscSecurityProviderHealth.Poor => SecurityProviderHealth.Poor,
                WscSecurityProviderHealth.Snooze => SecurityProviderHealth.Snooze,
                _ => SecurityProviderHealth.Unknown
            };
        }
        catch (Exception exception)
        {
            healthError = exception.Message;
        }

        bool? available = products.Count > 0
            ? true
            : health switch
            {
                SecurityProviderHealth.Good or
                    SecurityProviderHealth.NotMonitored or
                    SecurityProviderHealth.Poor or
                    SecurityProviderHealth.Snooze => true,
                _ => null
            };

        return new AntivirusData(
            products,
            available,
            health,
            JoinErrors(wmiError, healthError));
    }

    private static FirewallData ReadFirewall()
    {
        object? policyObject = null;
        try
        {
            Type policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2")
                ?? throw new InvalidOperationException(
                    "Windows Güvenlik Duvarı COM bileşeni bulunamadı.");
            policyObject = Activator.CreateInstance(policyType)
                ?? throw new InvalidOperationException(
                    "Windows Güvenlik Duvarı ilkesi açılamadı.");
            dynamic policy = policyObject;
            return new FirewallData(
                Convert.ToBoolean(
                    policy.FirewallEnabled[1],
                    CultureInfo.InvariantCulture),
                Convert.ToBoolean(
                    policy.FirewallEnabled[2],
                    CultureInfo.InvariantCulture),
                Convert.ToBoolean(
                    policy.FirewallEnabled[4],
                    CultureInfo.InvariantCulture));
        }
        finally
        {
            ReleaseComObject(policyObject);
        }
    }

    private static DefenderData ReadDefender()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\Microsoft\Windows\Defender"),
                new ObjectQuery(
                    "SELECT RealTimeProtectionEnabled, AntivirusEnabled, AntivirusSignatureLastUpdated FROM MSFT_MpComputerStatus"));
            using ManagementObjectCollection values = searcher.Get();
            foreach (ManagementBaseObject value in values)
            {
                using (value)
                {
                    return new DefenderData(
                        ReadBoolean(value, "RealTimeProtectionEnabled"),
                        ReadBoolean(value, "AntivirusEnabled"),
                        ReadDateTimeOffset(value, "AntivirusSignatureLastUpdated"));
                }
            }
        }
        catch (ManagementException exception) when (
            exception.ErrorCode is ManagementStatus.InvalidClass or
                ManagementStatus.InvalidNamespace or
                ManagementStatus.NotFound)
        {
            // Defender bu Windows kurulumunda sağlayıcı olarak bulunmuyor.
        }

        return new DefenderData(null, null, null);
    }

    private static async Task<ComponentResult<T>> RunComponentAsync<T>(
        Func<T> query,
        string componentName,
        CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            T value = await Task.Run(query)
                .WaitAsync(ComponentTimeout, cancellationToken)
                .ConfigureAwait(false);
            return new ComponentResult<T>(value, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TimeoutException)
        {
            return new ComponentResult<T>(
                null,
                $"{componentName} sorgusu {ComponentTimeout.TotalSeconds:0} saniye içinde tamamlanamadı.");
        }
        catch (Exception exception)
        {
            return new ComponentResult<T>(
                null,
                $"{componentName} sorgulanamadı: {exception.Message}");
        }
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

    private static uint? ReadUInt32(
        ManagementBaseObject value,
        string property)
    {
        try
        {
            return value[property] is null
                ? null
                : Convert.ToUInt32(value[property], CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private static bool? ReadBoolean(
        ManagementBaseObject value,
        string property)
    {
        try
        {
            return value[property] is null
                ? null
                : Convert.ToBoolean(value[property], CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    private static DateTimeOffset? ReadDateTimeOffset(
        ManagementBaseObject value,
        string property)
    {
        try
        {
            return value[property] switch
            {
                DateTime date => new DateTimeOffset(date),
                DateTimeOffset date => date,
                string text when !string.IsNullOrWhiteSpace(text) =>
                    new DateTimeOffset(ManagementDateTimeConverter.ToDateTime(text)),
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }

    private static string? JoinErrors(params string?[] errors)
    {
        string result = string.Join(
            " ",
            errors.Where(error => !string.IsNullOrWhiteSpace(error)));
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            try
            {
                Marshal.ReleaseComObject(value);
            }
            catch
            {
                // Yerel COM RCW kapanışı en iyi çabayla yapılır.
            }
        }
    }

    private const uint WscSecurityProviderAntivirus = 0x4;

    [DllImport("wscapi.dll")]
    private static extern int WscGetSecurityProviderHealth(
        uint providers,
        out WscSecurityProviderHealth health);

    private enum WscSecurityProviderHealth
    {
        Good = 0,
        NotMonitored = 1,
        Poor = 2,
        Snooze = 3,
        Error = 4
    }

    private sealed record AntivirusData(
        IReadOnlyList<AntivirusProductInformation> Products,
        bool? Available,
        SecurityProviderHealth Health,
        string? Error);

    private sealed record FirewallData(
        bool DomainEnabled,
        bool PrivateEnabled,
        bool PublicEnabled);

    private sealed record DefenderData(
        bool? RealtimeProtectionEnabled,
        bool? AntivirusEnabled,
        DateTimeOffset? SignatureUpdatedAt);

    private sealed record ComponentResult<T>(T? Value, string? Error)
        where T : class;
}
