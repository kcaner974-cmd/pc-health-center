using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IDiskUsageAnalysisService
{
    Task<IReadOnlyList<DiskUsageCategory>> GetTopLevelFolderUsageAsync(
        string driveRoot,
        IProgress<DiskUsageCategory>? progress = null,
        CancellationToken cancellationToken = default);
}
