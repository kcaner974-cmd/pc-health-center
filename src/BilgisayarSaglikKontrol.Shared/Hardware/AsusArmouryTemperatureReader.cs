using System.Management;
using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol;

/// <summary>
/// ASUS'un Armoury Crate içinde kullandığı salt-okunur BIOS/WMI sıcaklık
/// çağrısını kullanır. Bu okuyucu yalnızca CPU sıcaklığı için bir fallback'tir.
/// </summary>
internal sealed class AsusArmouryTemperatureReader : IDisposable
{
    private const uint CpuTemperatureDeviceId = 0x00120094;
    private const uint PresenceBit = 0x00010000;
    private const uint TemperatureMask = 0x000000FF;

    private ManagementObject? _wmiInstance;
    private bool _initializationAttempted;

    public double? ReadCpuTemperature()
    {
        try
        {
            ManagementObject? instance = GetWmiInstance();
            if (instance is null)
            {
                return null;
            }

            using ManagementBaseObject input =
                instance.GetMethodParameters("DSTS");
            input["Device_ID"] = CpuTemperatureDeviceId;
            using ManagementBaseObject? output = instance.InvokeMethod(
                "DSTS",
                input,
                null);

            if (output?["device_status"] is null)
            {
                return null;
            }

            uint rawValue = Convert.ToUInt32(output["device_status"]);
            if ((rawValue & PresenceBit) == 0)
            {
                return null;
            }

            uint temperature = rawValue & TemperatureMask;
            return temperature is >= 1 and <= 125
                ? temperature
                : null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (ManagementException)
        {
            return null;
        }
        catch (COMException)
        {
            return null;
        }
    }

    private ManagementObject? GetWmiInstance()
    {
        if (_wmiInstance is not null)
        {
            return _wmiInstance;
        }

        if (_initializationAttempted)
        {
            return null;
        }

        _initializationAttempted = true;
        var scope = new ManagementScope(@"\\.\root\wmi");
        scope.Connect();

        using (var searcher = new ManagementObjectSearcher(
                   scope,
                   new ObjectQuery("SELECT * FROM AsusAtkWmi_WMNB")))
        using (ManagementObjectCollection instances = searcher.Get())
        {
            foreach (ManagementObject instance in instances)
            {
                _wmiInstance = instance;
                return _wmiInstance;
            }
        }

        // Bazı ASUS BIOS sürümleri dinamik WMI örneğini listede göstermez.
        // Armoury Crate'in kullandığı ATK veri bloğunun bilinen örnek yolunu
        // bu durumda doğrudan açmayı deneriz.
        var fallbackPath = new ManagementPath(
            @"AsusAtkWmi_WMNB.InstanceName='ACPI\\PNP0C14\\ATK_0'");
        var fallback = new ManagementObject(scope, fallbackPath, null);
        fallback.Get();
        _wmiInstance = fallback;
        return _wmiInstance;
    }

    public void Dispose()
    {
        _wmiInstance?.Dispose();
        _wmiInstance = null;
    }
}
