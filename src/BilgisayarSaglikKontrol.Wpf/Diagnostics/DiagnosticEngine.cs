using System.Diagnostics;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public sealed class DiagnosticEngine : IDiagnosticEngine
{
    private const int ResolvedHistoryCapacity = 50;
    private readonly IReadOnlyList<IDiagnosticRule> _rules;
    private readonly Dictionary<string, DiagnosticResult> _active =
        new(StringComparer.Ordinal);
    private readonly Queue<DiagnosticResult> _resolved = new();
    private readonly SemaphoreSlim _evaluationLock = new(1, 1);
    private readonly object _stateLock = new();
    private bool _disposed;

    public DiagnosticEngine(IEnumerable<IDiagnosticRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules.ToArray();
        if (_rules.Count == 0)
        {
            throw new ArgumentException("En az bir diagnostic rule gereklidir.", nameof(rules));
        }

        string? duplicateId = _rules
            .GroupBy(rule => rule.Id, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1)
            ?.Key;
        if (duplicateId is not null)
        {
            throw new ArgumentException($"Aynı diagnostic rule Id değeri birden fazla kullanılamaz: {duplicateId}", nameof(rules));
        }
    }

    public IReadOnlyList<DiagnosticResult> ActiveFindings
    {
        get
        {
            lock (_stateLock)
            {
                return OrderFindings(_active.Values).ToArray();
            }
        }
    }

    public IReadOnlyList<DiagnosticResult> ResolvedFindings
    {
        get
        {
            lock (_stateLock)
            {
                return _resolved.Reverse().ToArray();
            }
        }
    }

    public async Task<IReadOnlyList<DiagnosticResult>> EvaluateAsync(
        DiagnosticContext context,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(context);
        await _evaluationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (IDiagnosticRule rule in _rules)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DiagnosticResult? current;
                lock (_stateLock)
                {
                    _active.TryGetValue(rule.Id, out current);
                }

                try
                {
                    DiagnosticRuleEvaluation evaluation = rule.Evaluate(context, current);
                    ApplyEvaluation(rule, context, current, evaluation);
                }
                catch (Exception exception)
                {
                    string message = $"[{context.EvaluatedAt:O}] Diagnostic rule '{rule.Id}' başarısız oldu: {exception}";
                    Debug.WriteLine(message);
                    Trace.TraceError(message);
                    continue;
                }
            }

            return ActiveFindings;
        }
        finally
        {
            _evaluationLock.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        _evaluationLock.Dispose();
        lock (_stateLock)
        {
            _active.Clear();
            _resolved.Clear();
        }
        return ValueTask.CompletedTask;
    }

    private void ApplyEvaluation(
        IDiagnosticRule rule,
        DiagnosticContext context,
        DiagnosticResult? current,
        DiagnosticRuleEvaluation evaluation)
    {
        lock (_stateLock)
        {
            switch (evaluation.Action)
            {
                case DiagnosticRuleAction.NoChange:
                    return;

                case DiagnosticRuleAction.Report:
                    DiagnosticResult candidate = evaluation.Finding ??
                        throw new InvalidOperationException($"{rule.Id} Report sonucunda finding döndürmedi.");
                    if (!string.Equals(candidate.Id, rule.Id, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"{rule.Id} farklı bir finding Id döndürdü: {candidate.Id}");
                    }
                    _active[rule.Id] = candidate with
                    {
                        DetectedAt = current?.DetectedAt ?? candidate.DetectedAt,
                        IsActive = true
                    };
                    return;

                case DiagnosticRuleAction.Resolve:
                    if (current is null)
                    {
                        return;
                    }
                    _active.Remove(rule.Id);
                    _resolved.Enqueue(current with
                    {
                        IsActive = false,
                        TechnicalDetails = AppendResolvedAt(
                            current.TechnicalDetails,
                            context.EvaluatedAt)
                    });
                    while (_resolved.Count > ResolvedHistoryCapacity)
                    {
                        _resolved.Dequeue();
                    }
                    return;

                default:
                    throw new ArgumentOutOfRangeException(nameof(evaluation));
            }
        }
    }

    private static IEnumerable<DiagnosticResult> OrderFindings(
        IEnumerable<DiagnosticResult> findings) => findings
        .OrderByDescending(finding => finding.Severity)
        .ThenBy(finding => finding.DetectedAt)
        .ThenBy(finding => finding.Id, StringComparer.Ordinal);

    private static string AppendResolvedAt(string? technicalDetails, DateTimeOffset resolvedAt)
    {
        string suffix = $"Çözülme zamanı: {resolvedAt:O}";
        return string.IsNullOrWhiteSpace(technicalDetails)
            ? suffix
            : $"{technicalDetails}{Environment.NewLine}{suffix}";
    }
}
