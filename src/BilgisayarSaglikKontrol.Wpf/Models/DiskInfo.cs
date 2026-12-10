namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record DiskInfo(
    string DriveLetter,
    string VolumeLabel,
    string FileSystem,
    long TotalBytes,
    long UsedBytes,
    long FreeBytes,
    double UsagePercent,
    bool IsSystemDrive,
    string DriveType,
    string PhysicalDiskType);
