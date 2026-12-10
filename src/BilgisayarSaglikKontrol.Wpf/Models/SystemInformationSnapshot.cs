namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record SystemSummary(
    string? ComputerName,
    string? OperatingSystemName,
    string? WindowsVersion,
    string? WindowsBuild,
    TimeSpan Uptime,
    DateTimeOffset LastBootTime)
{
    public string? FullOperatingSystemName
    {
        get
        {
            string value = string.Join(
                " ",
                new[] { OperatingSystemName, WindowsVersion }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));
            return string.IsNullOrWhiteSpace(WindowsBuild)
                ? NullIfEmpty(value)
                : $"{value} (Derleme {WindowsBuild})";
        }
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}

public sealed record SystemInformationSnapshot(
    SystemSummary Summary,
    string? UserName,
    string? UserDomain,
    string? SystemArchitecture,
    string? SystemManufacturer,
    string? SystemModel,
    string? ProcessorModel,
    uint? PhysicalCoreCount,
    uint? LogicalProcessorCount,
    uint? MaximumClockSpeedMhz,
    ulong? TotalMemoryBytes,
    ulong? AvailableMemoryBytes,
    string? BaseboardManufacturer,
    string? BaseboardModel,
    string? BiosManufacturer,
    string? BiosVersion,
    DateTimeOffset? BiosReleaseDate,
    string? SystemDrive,
    string? NetworkAdapterName,
    string? LocalIpv4Address,
    string? MacAddress,
    uint? TotalMemorySlotCount,
    IReadOnlyList<MemoryModuleInfo> MemoryModules);
