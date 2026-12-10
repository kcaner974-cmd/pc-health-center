using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IDashboardService
{
    void BeginSession();

    Task<DashboardSnapshot> GetSnapshotAsync(
        CancellationToken cancellationToken = default);
}
