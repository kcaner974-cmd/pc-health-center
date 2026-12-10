using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface ICorporateNetworkDiagnosticService
{
    Task<CorporateNetworkSnapshot> GetSnapshotAsync(NetworkSnapshot networkSnapshot, bool forceRefresh = false, CancellationToken cancellationToken = default);
}
