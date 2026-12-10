namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class DefenderSignatureAgeRule : DiagnosticRule
{
    public DefenderSignatureAgeRule() : base("security.defender-signature-age")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        DateTimeOffset? updatedAt = context.Snapshot.SecuritySnapshot?.DefenderSignatureUpdatedAt;
        if (!updatedAt.HasValue || updatedAt.Value > context.EvaluatedAt)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        TimeSpan age = context.EvaluatedAt - updatedAt.Value;
        DiagnosticSeverity? severity = age >= DiagnosticThresholds.DefenderSignatureHighAge
            ? DiagnosticSeverity.High
            : age >= DiagnosticThresholds.DefenderSignatureWarningAge
                ? DiagnosticSeverity.Warning
                : null;
        if (!severity.HasValue)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Microsoft Defender güvenlik imzaları güncel değil",
                $"Defender imzalarının son güncellemesinin üzerinden {Math.Floor(age.TotalDays):0} gün geçti.",
                DiagnosticCategory.Security,
                severity.Value,
                "Defender imza yaşı",
                $"{Math.Floor(age.TotalDays):0} gün",
                "7+ gün uyarı, 14+ gün yüksek",
                null,
                "Windows Update veya Windows Güvenliği üzerinden güvenlik imzalarını güncelleyin.",
                "SecurityStatusService / MSFT_MpComputerStatus",
                null,
                DiagnosticActionTarget.Updates));
    }
}
