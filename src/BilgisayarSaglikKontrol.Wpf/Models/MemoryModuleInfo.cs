namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record MemoryModuleInfo(
    string? Slot,
    ulong? CapacityBytes,
    string? Manufacturer,
    string? PartNumber,
    uint? SpeedMhz,
    uint? ConfiguredSpeedMhz,
    string? MemoryType);

public sealed record MemoryHardwareInfo(
    uint? TotalSlotCount,
    IReadOnlyList<MemoryModuleInfo> Modules);
