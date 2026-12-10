namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public enum NetworkRuleObservation
{
    Unknown,
    Success,
    Failure
}

public abstract class ConsecutiveNetworkRule(string id) : DiagnosticRule(id)
{
    private DateTimeOffset? _lastSnapshotTimestamp;
    private DateTimeOffset? _firstFailureTimestamp;
    private int _consecutiveFailures;
    private int _consecutiveSuccesses;

    protected virtual int FailuresRequired => 2;
    protected virtual int SuccessesRequiredToResolve => 2;

    public sealed override DiagnosticRuleEvaluation Evaluate(
        DiagnosticContext context,
        DiagnosticResult? activeFinding)
    {
        DateTimeOffset? sourceTimestamp = context.Snapshot.NetworkSnapshotTimestamp;
        if (!sourceTimestamp.HasValue || sourceTimestamp == _lastSnapshotTimestamp)
        {
            return DiagnosticRuleEvaluation.NoChange();
        }

        if (_lastSnapshotTimestamp.HasValue && sourceTimestamp < _lastSnapshotTimestamp)
        {
            _consecutiveFailures = 0;
            _consecutiveSuccesses = 0;
            _firstFailureTimestamp = null;
        }
        _lastSnapshotTimestamp = sourceTimestamp;

        NetworkRuleObservation observation = Classify(context);
        switch (observation)
        {
            case NetworkRuleObservation.Unknown:
                return DiagnosticRuleEvaluation.NoChange();

            case NetworkRuleObservation.Success:
                _consecutiveFailures = 0;
                _firstFailureTimestamp = null;
                _consecutiveSuccesses++;
                if (activeFinding is not null &&
                    _consecutiveSuccesses >= SuccessesRequiredToResolve)
                {
                    return DiagnosticRuleEvaluation.Resolve();
                }
                return DiagnosticRuleEvaluation.NoChange();

            case NetworkRuleObservation.Failure:
                _consecutiveSuccesses = 0;
                _consecutiveFailures++;
                _firstFailureTimestamp ??= sourceTimestamp;
                if (_consecutiveFailures >= FailuresRequired || activeFinding is not null)
                {
                    TimeSpan duration = sourceTimestamp.Value - _firstFailureTimestamp.Value;
                    return DiagnosticRuleEvaluation.Report(
                        CreateNetworkFinding(
                            context,
                            _consecutiveFailures,
                            duration));
                }
                return DiagnosticRuleEvaluation.NoChange();

            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    protected abstract NetworkRuleObservation Classify(DiagnosticContext context);

    protected abstract DiagnosticResult CreateNetworkFinding(
        DiagnosticContext context,
        int consecutiveFailures,
        TimeSpan duration);

    protected static string StateText(Models.NetworkCheckState? state) => state switch
    {
        Models.NetworkCheckState.Success => "Başarılı",
        Models.NetworkCheckState.Failure => "Başarısız",
        Models.NetworkCheckState.Timeout => "Zaman aşımı",
        _ => "Test edilmedi"
    };
}
