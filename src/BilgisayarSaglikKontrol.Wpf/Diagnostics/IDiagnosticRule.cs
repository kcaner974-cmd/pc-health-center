namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public interface IDiagnosticRule
{
    string Id { get; }

    DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding);
}
