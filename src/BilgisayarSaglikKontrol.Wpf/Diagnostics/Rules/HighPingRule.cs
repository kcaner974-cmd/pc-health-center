namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public sealed class HighPingRule : DiagnosticRule
{
    private readonly Queue<DiagnosticObservation> _observations = new();
    private DateTimeOffset? _lastNetworkTimestamp;

    public HighPingRule() : base("network.sustained-high-ping")
    {
    }

    public override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        DateTimeOffset? timestamp = context.Snapshot.NetworkSnapshotTimestamp;
        if (!timestamp.HasValue || timestamp == _lastNetworkTimestamp ||
            !context.Snapshot.PingMilliseconds.HasValue)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }
        _lastNetworkTimestamp = timestamp;
        _observations.Enqueue(new DiagnosticObservation(
            timestamp.Value,
            context.Snapshot.PingMilliseconds.Value));
        while (_observations.Count > 3)
        {
            _observations.Dequeue();
        }

        DiagnosticSeverity? severity = null;
        string threshold = string.Empty;
        if (_observations.Count >= 2 && _observations.TakeLast(2).All(item => item.Value > 300D))
        {
            severity = DiagnosticSeverity.High;
            threshold = "2 ardışık ağ snapshot'ında >300 ms";
        }
        else if (_observations.Count >= 3 && _observations.All(item => item.Value > 150D))
        {
            severity = DiagnosticSeverity.Warning;
            threshold = "3 ardışık ağ snapshot'ında >150 ms";
        }
        else if (_observations.Count >= 3 && _observations.All(item => item.Value >= 80D))
        {
            severity = DiagnosticSeverity.Info;
            threshold = "3 ardışık ağ snapshot'ında ≥80 ms";
        }

        if (severity.HasValue)
        {
            TimeSpan duration = _observations.Last().Timestamp - _observations.First().Timestamp;
            return DiagnosticRuleEvaluation.Report(
                CreateFinding(
                    context,
                    "Ağ gecikmesi uzun süredir yüksek",
                    "Canlı NetworkService ping ölçümü birkaç farklı cache yenilemesinde yüksek kaldı.",
                    DiagnosticCategory.Network,
                    severity.Value,
                    "Canlı ping",
                    $"{context.Snapshot.PingMilliseconds.Value:0.0} ms",
                    threshold,
                    duration,
                    "Kablosuz sinyal kalitesini ve ağ üzerindeki yoğun trafiği kontrol edin.",
                    "NetworkService cached ping snapshots",
                    string.Join(", ", _observations.Select(item => $"{item.Value:0.0} ms")),
                    DiagnosticActionTarget.Network));
        }

        if (activeFinding is not null &&
            _observations.Count >= 2 &&
            _observations.TakeLast(2).All(item => item.Value < 70D))
        {
            return DiagnosticRuleEvaluation.Resolve();
        }

        return DiagnosticRuleEvaluation.NoChange();
    }
}
