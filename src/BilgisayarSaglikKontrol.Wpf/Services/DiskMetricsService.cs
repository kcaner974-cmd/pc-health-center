using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class DiskMetricsService : IDiskMetricsService
{
    public Task<IReadOnlyList<DiskInfo>> GetFixedDrivesAsync(
        CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<DiskInfo>>(
            () => ReadFixedDrives(cancellationToken),
            cancellationToken);

    public async Task<DiskInfo?> GetSystemDriveAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DiskInfo> drives = await GetFixedDrivesAsync(cancellationToken)
            .ConfigureAwait(false);
        return drives.FirstOrDefault(drive => drive.IsSystemDrive);
    }

    private static IReadOnlyList<DiskInfo> ReadFixedDrives(
        CancellationToken cancellationToken)
    {
        var metrics = new List<DiskInfo>();
        string? systemRoot = GetSystemRoot();

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
            {
                continue;
            }

            try
            {
                long totalBytes = drive.TotalSize;
                long freeBytes = drive.TotalFreeSpace;
                long usedBytes = Math.Max(0L, totalBytes - freeBytes);
                double usagePercent = totalBytes <= 0
                    ? 0D
                    : usedBytes / (double)totalBytes * 100D;
                bool isSystemDrive = string.Equals(
                    Path.GetPathRoot(drive.Name),
                    systemRoot,
                    StringComparison.OrdinalIgnoreCase);

                metrics.Add(new DiskInfo(
                    drive.Name,
                    drive.VolumeLabel,
                    drive.DriveFormat,
                    totalBytes,
                    usedBytes,
                    freeBytes,
                    Math.Clamp(usagePercent, 0D, 100D),
                    isSystemDrive,
                    FormatDriveType(drive.DriveType),
                    ResolvePhysicalDiskType(drive.Name, cancellationToken)));
            }
            catch (IOException exception)
            {
                LogDriveWarning(drive.Name, exception);
            }
            catch (UnauthorizedAccessException exception)
            {
                LogDriveWarning(drive.Name, exception);
            }
        }

        return metrics;
    }

    private static string ResolvePhysicalDiskType(
        string driveName,
        CancellationToken cancellationToken)
    {
        try
        {
            string logicalDiskId = driveName.TrimEnd('\\');
            uint? diskIndex = FindPhysicalDiskIndex(
                logicalDiskId,
                cancellationToken);
            if (!diskIndex.HasValue)
            {
                return "Bilinmiyor";
            }

            using var searcher = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\Microsoft\Windows\Storage"),
                new ObjectQuery(
                    $"SELECT MediaType, BusType FROM MSFT_PhysicalDisk WHERE DeviceId = '{diskIndex.Value.ToString(CultureInfo.InvariantCulture)}'"));
            using ManagementObjectCollection results = searcher.Get();

            foreach (ManagementBaseObject physicalDisk in results)
            {
                using (physicalDisk)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    uint? busType = ReadUInt32(physicalDisk, "BusType");
                    uint? mediaType = ReadUInt32(physicalDisk, "MediaType");

                    if (busType == 17)
                    {
                        return "NVMe";
                    }

                    if (mediaType == 4)
                    {
                        return "SSD";
                    }

                    if (mediaType == 3)
                    {
                        return "HDD";
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            Trace.TraceWarning(
                $"Fiziksel disk türü belirlenemedi ({driveName}): {exception.Message}");
        }

        return "Bilinmiyor";
    }

    private static uint? FindPhysicalDiskIndex(
        string logicalDiskId,
        CancellationToken cancellationToken)
    {
        string partitionQuery =
            $"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{EscapeWql(logicalDiskId)}'}} "
            + "WHERE AssocClass=Win32_LogicalDiskToPartition";

        using var partitionSearcher = new ManagementObjectSearcher(
            new ManagementScope(@"\\.\root\cimv2"),
            new ObjectQuery(partitionQuery));
        using ManagementObjectCollection partitions = partitionSearcher.Get();

        foreach (ManagementBaseObject partition in partitions)
        {
            using (partition)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string? partitionId = Convert.ToString(
                    partition["DeviceID"],
                    CultureInfo.InvariantCulture);
                if (string.IsNullOrWhiteSpace(partitionId))
                {
                    continue;
                }

                string diskQuery =
                    $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{EscapeWql(partitionId)}'}} "
                    + "WHERE AssocClass=Win32_DiskDriveToDiskPartition";
                using var diskSearcher = new ManagementObjectSearcher(
                    new ManagementScope(@"\\.\root\cimv2"),
                    new ObjectQuery(diskQuery));
                using ManagementObjectCollection disks = diskSearcher.Get();

                foreach (ManagementBaseObject disk in disks)
                {
                    using (disk)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        return ReadUInt32(disk, "Index");
                    }
                }
            }
        }

        return null;
    }

    private static string? GetSystemRoot()
    {
        string windowsDirectory = Environment.GetFolderPath(
            Environment.SpecialFolder.Windows);
        return Path.GetPathRoot(windowsDirectory);
    }

    private static string FormatDriveType(DriveType driveType) =>
        driveType switch
        {
            DriveType.Fixed => "Sabit Disk",
            DriveType.Removable => "Çıkarılabilir Disk",
            DriveType.Network => "Ağ Sürücüsü",
            DriveType.CDRom => "Optik Sürücü",
            DriveType.Ram => "RAM Disk",
            _ => "Bilinmiyor"
        };

    private static uint? ReadUInt32(ManagementBaseObject value, string property) =>
        value[property] is null
            ? null
            : Convert.ToUInt32(value[property], CultureInfo.InvariantCulture);

    private static string EscapeWql(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "\\'", StringComparison.Ordinal);

    private static void LogDriveWarning(string driveName, Exception exception)
    {
        Trace.TraceWarning(
            $"Disk metrikleri okunamadı ({driveName}): {exception.Message}");
    }
}
