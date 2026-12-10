using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IDiskMetricsService
{
    Task<IReadOnlyList<DiskInfo>> GetFixedDrivesAsync(
        CancellationToken cancellationToken = default);

    Task<DiskInfo?> GetSystemDriveAsync(
        CancellationToken cancellationToken = default);
}
