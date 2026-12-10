namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public sealed record DiagnosticRecommendation(
    string Text,
    DiagnosticActionTarget ActionTarget = DiagnosticActionTarget.None,
    string? ActionLabel = null)
{
    public bool HasAction => ActionTarget != DiagnosticActionTarget.None;
}
