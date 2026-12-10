namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class PacketLossRule : DiagnosticRule
{
    private static readonly TimeSpan MaximumResultAge = TimeSpan.FromHours(24);

    public PacketLossRule() : base("network.packet-loss")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        double? packetLoss = context.Snapshot.PacketLossPercent;
        DateTimeOffset? testDate = context.Snapshot.LastSpeedTestDate;
        if (!packetLoss.HasValue || !testDate.HasValue)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        TimeSpan age = context.EvaluatedAt - testDate.Value;
        if (age < TimeSpan.Zero || age > MaximumResultAge)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        if (packetLoss.Value <= 2D)
        {
            return activeFinding is null
                ? DiagnosticRuleEvaluation.NoChange()
                : DiagnosticRuleEvaluation.Resolve();
        }

        DiagnosticSeverity severity = packetLoss.Value switch
        {
            > 10D => DiagnosticSeverity.Critical,
            > 5D => DiagnosticSeverity.High,
            _ => DiagnosticSeverity.Warning
        };
        return DiagnosticRuleEvaluation.Report(
            CreateFinding(
                context,
                "Son hız testinde paket kaybı ölçüldü",
                "Son 24 saat içindeki gerçek Ookla hız testinde normal toleransın üzerinde paket kaybı raporlandı.",
                DiagnosticCategory.Network,
                severity,
                "Paket kaybı",
                FormatPercent(packetLoss),
                ">%2 uyarı, >%5 yüksek, >%10 kritik; yalnızca 24 saatten yeni sonuç",
                null,
                "Bağlantı kararlılığını kontrol edin ve gerekirse testi kablolu bağlantıyla yeniden çalıştırın.",
                "SpeedTestService local Ookla history",
                $"Test zamanı: {testDate.Value:O}; sonuç yaşı: {age.TotalHours:0.0} saat; paket kaybı: %{packetLoss.Value:0.0}.",
                DiagnosticActionTarget.Network));
    }
}
