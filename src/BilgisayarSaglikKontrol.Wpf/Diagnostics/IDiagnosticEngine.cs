namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public interface IDiagnosticEngine : IAsyncDisposable
{
    IReadOnlyList<DiagnosticResult> ActiveFindings { get; }

    IReadOnlyList<DiagnosticResult> ResolvedFindings { get; }

    Task<IReadOnlyList<DiagnosticResult>> EvaluateAsync(
        DiagnosticContext context,
        CancellationToken cancellationToken = default);
}
