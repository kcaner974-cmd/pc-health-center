using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using BilgisayarSaglikKontrol.Shared;
using BilgisayarSaglikKontrol.Wpf.Models;
using Microsoft.Win32;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class SystemInformationService : ISystemInformationService
{
    private readonly IMemoryMetricsService _memoryMetricsService;
    private readonly IDiskMetricsService _diskMetricsService;
    private readonly SemaphoreSlim _hardwareLock = new(1, 1);
    private readonly SemaphoreSlim _summaryLock = new(1, 1);
    private StaticSystemSummary? _staticSummary;
    private HardwareInformation? _hardwareInformation;

    public SystemInformationService(
        IMemoryMetricsService memoryMetricsService,
        IDiskMetricsService diskMetricsService)
    {
        _memoryMetricsService = memoryMetricsService
            ?? throw new ArgumentNullException(nameof(memoryMetricsService));
        _diskMetricsService = diskMetricsService
            ?? throw new ArgumentNullException(nameof(diskMetricsService));
    }

    public async Task<SystemSummary> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        StaticSystemSummary staticSummary = await GetStaticSummaryAsync(
                cancellationToken)
            .ConfigureAwait(false);
        TimeSpan uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);

        return new SystemSummary(
            staticSummary.ComputerName,
            staticSummary.OperatingSystemName,
            staticSummary.WindowsVersion,
            staticSummary.WindowsBuild,
            uptime,
            DateTimeOffset.Now - uptime);
    }

    public async Task<SystemInformationSnapshot> GetDetailedInformationAsync(
        CancellationToken cancellationToken = default)
    {
        Task<SystemSummary> summaryTask = GetSummaryAsync(cancellationToken);
        Task<HardwareInformation> hardwareTask = GetHardwareInformationAsync(
            cancellationToken);
        Task<PhysicalMemoryMetrics?> memoryTask = ReadMemorySafelyAsync(
            cancellationToken);
        Task<DiskInfo?> diskTask = ReadSystemDiskSafelyAsync(cancellationToken);
        Task<NetworkInformation?> networkTask = Task.Run(
            ReadActiveNetworkInformation,
            cancellationToken);

        await Task.WhenAll(
                summaryTask,
                hardwareTask,
                memoryTask,
                diskTask,
                networkTask)
            .ConfigureAwait(false);

        HardwareInformation hardware = await hardwareTask.ConfigureAwait(false);
        PhysicalMemoryMetrics? memory = await memoryTask.ConfigureAwait(false);
        DiskInfo? disk = await diskTask.ConfigureAwait(false);
        NetworkInformation? network = await networkTask.ConfigureAwait(false);

        return new SystemInformationSnapshot(
            await summaryTask.ConfigureAwait(false),
            Environment.UserName,
            Environment.UserDomainName,
            FormatArchitecture(),
            hardware.SystemManufacturer,
            hardware.SystemModel,
            hardware.ProcessorModel,
            hardware.PhysicalCoreCount,
            hardware.LogicalProcessorCount,
            hardware.MaximumClockSpeedMhz,
            memory?.TotalBytes,
            memory?.AvailableBytes,
            hardware.BaseboardManufacturer,
            hardware.BaseboardModel,
            hardware.BiosManufacturer,
            hardware.BiosVersion,
            hardware.BiosReleaseDate,
            disk?.DriveLetter,
            network?.AdapterName,
            network?.Ipv4Address,
            network?.MacAddress,
            hardware.TotalMemorySlotCount,
            hardware.MemoryModules);
    }

    public async Task<MemoryHardwareInfo> GetMemoryHardwareAsync(
        CancellationToken cancellationToken = default)
    {
        HardwareInformation hardware = await GetHardwareInformationAsync(
                cancellationToken)
            .ConfigureAwait(false);
        return new MemoryHardwareInfo(
            hardware.TotalMemorySlotCount,
            hardware.MemoryModules);
    }

    private async Task<StaticSystemSummary> GetStaticSummaryAsync(
        CancellationToken cancellationToken)
    {
        if (_staticSummary is not null)
        {
            return _staticSummary;
        }

        await _summaryLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _staticSummary ??= await Task.Run(
                    ReadStaticSummary,
                    cancellationToken)
                .ConfigureAwait(false);
            return _staticSummary;
        }
        finally
        {
            _summaryLock.Release();
        }
    }

    private async Task<HardwareInformation> GetHardwareInformationAsync(
        CancellationToken cancellationToken)
    {
        if (_hardwareInformation is not null)
        {
            return _hardwareInformation;
        }

        await _hardwareLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _hardwareInformation ??= await Task.Run(
                    () => ReadHardwareInformation(cancellationToken),
                    cancellationToken)
                .ConfigureAwait(false);
            return _hardwareInformation;
        }
        finally
        {
            _hardwareLock.Release();
        }
    }

    private async Task<PhysicalMemoryMetrics?> ReadMemorySafelyAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            return await _memoryMetricsService.GetMetricsAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogFailure("RAM", exception);
            return null;
        }
    }

    private async Task<DiskInfo?> ReadSystemDiskSafelyAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            return await _diskMetricsService.GetSystemDriveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogFailure("sistem diski", exception);
            return null;
        }
    }

    private static StaticSystemSummary ReadStaticSummary()
    {
        string? operatingSystemName = null;
        string? windowsVersion = null;
        string? windowsBuild = null;

        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            operatingSystemName = Clean(key?.GetValue("ProductName") as string);
            windowsVersion = Clean(key?.GetValue("DisplayVersion") as string)
                ?? Clean(key?.GetValue("ReleaseId") as string);
            string? buildNumber = Clean(key?.GetValue("CurrentBuildNumber") as string);
            object? ubrValue = key?.GetValue("UBR");

            if (int.TryParse(
                    buildNumber,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int build)
                && build >= 22000
                && operatingSystemName?.Contains(
                    "Windows 10",
                    StringComparison.OrdinalIgnoreCase) == true)
            {
                operatingSystemName = operatingSystemName.Replace(
                    "Windows 10",
                    "Windows 11",
                    StringComparison.OrdinalIgnoreCase);
            }

            windowsBuild = string.IsNullOrWhiteSpace(buildNumber)
                ? null
                : $"{buildNumber}{FormatUbr(ubrValue)}";
        }
        catch (Exception exception)
        {
            LogFailure("Windows sürüm bilgisi", exception);
        }

        operatingSystemName ??= RuntimeInformation.OSDescription;
        return new StaticSystemSummary(
            Environment.MachineName,
            operatingSystemName,
            windowsVersion,
            windowsBuild);
    }

    private static HardwareInformation ReadHardwareInformation(
        CancellationToken cancellationToken)
    {
        var result = new HardwareInformation();

        TryQuery(
            "SELECT Manufacturer, Model FROM Win32_ComputerSystem",
            cancellationToken,
            managementObject =>
            {
                result.SystemManufacturer ??= ReadString(managementObject, "Manufacturer");
                result.SystemModel ??= ReadString(managementObject, "Model");
            });

        TryQuery(
            "SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor",
            cancellationToken,
            managementObject =>
            {
                result.ProcessorNames.Add(ReadString(managementObject, "Name"));
                result.PhysicalCoreCount = AddNullable(
                    result.PhysicalCoreCount,
                    ReadUInt32(managementObject, "NumberOfCores"));
                result.LogicalProcessorCount = AddNullable(
                    result.LogicalProcessorCount,
                    ReadUInt32(managementObject, "NumberOfLogicalProcessors"));
                uint? clockSpeed = ReadUInt32(managementObject, "MaxClockSpeed");
                if (clockSpeed.HasValue)
                {
                    result.MaximumClockSpeedMhz = Math.Max(
                        result.MaximumClockSpeedMhz ?? 0,
                        clockSpeed.Value);
                }
            });

        TryQuery(
            "SELECT Manufacturer, Product FROM Win32_BaseBoard",
            cancellationToken,
            managementObject =>
            {
                result.BaseboardManufacturer ??= ReadString(managementObject, "Manufacturer");
                result.BaseboardModel ??= ReadString(managementObject, "Product");
            });

        TryQuery(
            "SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS",
            cancellationToken,
            managementObject =>
            {
                result.BiosManufacturer ??= ReadString(managementObject, "Manufacturer");
                result.BiosVersion ??= ReadString(managementObject, "SMBIOSBIOSVersion");
                result.BiosReleaseDate ??= ReadManagementDate(
                    ReadString(managementObject, "ReleaseDate"));
            });

        TryQuery(
            "SELECT MemoryDevices FROM Win32_PhysicalMemoryArray",
            cancellationToken,
            managementObject =>
            {
                uint? slotCount = ReadUInt32(managementObject, "MemoryDevices");
                result.TotalMemorySlotCount = AddNullable(
                    result.TotalMemorySlotCount,
                    slotCount);
            });

        TryQuery(
            "SELECT DeviceLocator, BankLabel, Capacity, Manufacturer, PartNumber, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, MemoryType FROM Win32_PhysicalMemory",
            cancellationToken,
            managementObject =>
            {
                result.MemoryModules.Add(new MemoryModuleInfo(
                    ReadString(managementObject, "DeviceLocator")
                        ?? ReadString(managementObject, "BankLabel"),
                    ReadUInt64(managementObject, "Capacity"),
                    ReadString(managementObject, "Manufacturer"),
                    ReadString(managementObject, "PartNumber"),
                    ReadUInt32(managementObject, "Speed"),
                    ReadUInt32(managementObject, "ConfiguredClockSpeed"),
                    MapMemoryType(
                        ReadUInt32(managementObject, "SMBIOSMemoryType")
                        ?? ReadUInt32(managementObject, "MemoryType"))));
            });

        result.ProcessorModel = string.Join(
            ", ",
            result.ProcessorNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase));
        result.ProcessorModel = Clean(result.ProcessorModel);
        return result;
    }

    private static NetworkInformation? ReadActiveNetworkInformation()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(networkInterface =>
                    networkInterface.OperationalStatus == OperationalStatus.Up
                    && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .Select(networkInterface =>
                {
                    IPInterfaceProperties properties = networkInterface.GetIPProperties();
                    string? ipv4 = properties.UnicastAddresses
                        .Select(address => address.Address)
                        .FirstOrDefault(IsUsableIpv4)
                        ?.ToString();
                    bool hasIpv4Gateway = properties.GatewayAddresses.Any(
                        gateway => gateway.Address.AddressFamily == AddressFamily.InterNetwork
                                   && !gateway.Address.Equals(IPAddress.Any));
                    string macAddress = string.Join(
                        "-",
                        networkInterface.GetPhysicalAddress()
                            .GetAddressBytes()
                            .Select(value => value.ToString("X2", CultureInfo.InvariantCulture)));

                    return new
                    {
                        Information = new NetworkInformation(
                            Clean(networkInterface.Description) ?? networkInterface.Name,
                            ipv4,
                            Clean(macAddress)),
                        HasGateway = hasIpv4Gateway,
                        HasIpv4 = ipv4 is not null,
                        networkInterface.Speed
                    };
                })
                .Where(candidate => candidate.HasIpv4)
                .OrderByDescending(candidate => candidate.HasGateway)
                .ThenByDescending(candidate => candidate.Speed)
                .Select(candidate => candidate.Information)
                .FirstOrDefault();
        }
        catch (Exception exception)
        {
            LogFailure("aktif ağ bağdaştırıcısı", exception);
            return null;
        }
    }

    private static bool IsUsableIpv4(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetwork
        && !IPAddress.IsLoopback(address)
        && !address.ToString().StartsWith("169.254.", StringComparison.Ordinal);

    private static void TryQuery(
        string query,
        CancellationToken cancellationToken,
        Action<ManagementBaseObject> readObject)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\cimv2"),
                new ObjectQuery(query));
            using ManagementObjectCollection results = searcher.Get();
            foreach (ManagementBaseObject managementObject in results)
            {
                using (managementObject)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    readObject(managementObject);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogFailure(query, exception);
        }
    }

    private static string FormatArchitecture() =>
        Environment.Is64BitOperatingSystem
            ? $"64-bit ({RuntimeInformation.OSArchitecture})"
            : $"32-bit ({RuntimeInformation.OSArchitecture})";

    private static string? ReadString(ManagementBaseObject value, string property) =>
        Clean(Convert.ToString(value[property], CultureInfo.InvariantCulture));

    private static uint? ReadUInt32(ManagementBaseObject value, string property) =>
        value[property] is null
            ? null
            : Convert.ToUInt32(value[property], CultureInfo.InvariantCulture);

    private static ulong? ReadUInt64(ManagementBaseObject value, string property) =>
        value[property] is null
            ? null
            : Convert.ToUInt64(value[property], CultureInfo.InvariantCulture);

    private static DateTimeOffset? ReadManagementDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            return new DateTimeOffset(ManagementDateTimeConverter.ToDateTime(value));
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static uint? AddNullable(uint? first, uint? second) =>
        first.HasValue || second.HasValue
            ? (first ?? 0) + (second ?? 0)
            : null;

    private static string? MapMemoryType(uint? type) =>
        type switch
        {
            20 => "DDR",
            21 => "DDR2",
            22 => "DDR2 FB-DIMM",
            24 => "DDR3",
            26 => "DDR4",
            27 => "LPDDR",
            28 => "LPDDR2",
            29 => "LPDDR3",
            30 => "LPDDR4",
            34 => "DDR5",
            35 => "LPDDR5",
            _ => null
        };

    private static string FormatUbr(object? value) =>
        value is int ubr
            ? $".{ubr.ToString(CultureInfo.InvariantCulture)}"
            : string.Empty;

    private static string? Clean(string? value)
    {
        string? result = value?.Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static void LogFailure(string component, Exception exception)
    {
        string message = $"Sistem bilgisi okunamadı ({component}): {exception}";
        Debug.WriteLine(message);
        Trace.TraceError(message);
    }

    private sealed record StaticSystemSummary(
        string ComputerName,
        string? OperatingSystemName,
        string? WindowsVersion,
        string? WindowsBuild);

    private sealed class HardwareInformation
    {
        public string? SystemManufacturer { get; set; }
        public string? SystemModel { get; set; }
        public List<string?> ProcessorNames { get; } = [];
        public string? ProcessorModel { get; set; }
        public uint? PhysicalCoreCount { get; set; }
        public uint? LogicalProcessorCount { get; set; }
        public uint? MaximumClockSpeedMhz { get; set; }
        public string? BaseboardManufacturer { get; set; }
        public string? BaseboardModel { get; set; }
        public string? BiosManufacturer { get; set; }
        public string? BiosVersion { get; set; }
        public DateTimeOffset? BiosReleaseDate { get; set; }
        public uint? TotalMemorySlotCount { get; set; }
        public List<MemoryModuleInfo> MemoryModules { get; } = [];
    }

    private sealed record NetworkInformation(
        string? AdapterName,
        string? Ipv4Address,
        string? MacAddress);
}
