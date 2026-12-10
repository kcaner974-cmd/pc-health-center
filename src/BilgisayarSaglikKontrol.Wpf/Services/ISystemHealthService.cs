using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface ISystemHealthService
{
    SystemHealthSnapshot? Current { get; }

    SystemHealthSnapshot Update(
        IEnumerable<DiagnosticResult> activeFindings,
        SecurityEvaluation? securityEvaluation,
        DateTimeOffset calculatedAt);
}
