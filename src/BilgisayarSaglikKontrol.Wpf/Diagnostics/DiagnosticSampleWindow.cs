namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public readonly record struct DiagnosticObservation(
    DateTimeOffset Timestamp,
    double Value);

public readonly record struct ThresholdEvidence(
    int MatchingCount,
    int TotalCount,
    TimeSpan ObservedDuration,
    double LatestValue)
{
    public double MatchRatio =>
        TotalCount == 0 ? 0D : MatchingCount / (double)TotalCount;
}

public static class DiagnosticSampleWindow
{
    public static ThresholdEvidence? Evaluate(
        IEnumerable<DiagnosticObservation> observations,
        DateTimeOffset evaluatedAt,
        TimeSpan requiredDuration,
        Func<double, bool> predicate,
        double requiredRatio = 0.8D)
    {
        int minimumSamples = Math.Max(1, (int)Math.Ceiling(requiredDuration.TotalSeconds));
        DateTimeOffset start = evaluatedAt - requiredDuration;
        List<DiagnosticObservation> window = observations
            .Where(observation => observation.Timestamp >= start &&
                                  observation.Timestamp <= evaluatedAt + TimeSpan.FromSeconds(1))
            .OrderBy(observation => observation.Timestamp)
            .ToList();

        if (window.Count < minimumSamples)
        {
            return null;
        }

        TimeSpan observedDuration = window[^1].Timestamp - window[0].Timestamp;
        TimeSpan minimumSpan = TimeSpan.FromSeconds(Math.Max(0D, requiredDuration.TotalSeconds - 1D));
        if (observedDuration < minimumSpan)
        {
            return null;
        }

        int matching = window.Count(observation => predicate(observation.Value));
        if (matching / (double)window.Count < requiredRatio)
        {
            return null;
        }

        return new ThresholdEvidence(
            matching,
            window.Count,
            observedDuration,
            window[^1].Value);
    }

    public static string Describe(ThresholdEvidence evidence, string condition) =>
        $"Son {evidence.TotalCount} geçerli örneğin {evidence.MatchingCount} tanesi {condition}.";
}
