namespace Lucene.Support;

public class ConditionEvaluationResult
{
    private ConditionEvaluationResult(bool enabled, string? reason)
    {
        IsEnabled = enabled;
        Reason = reason;
    }

    public bool IsEnabled { get; }

    public string? Reason { get; }

    public static ConditionEvaluationResult Enabled(string? reason = null) => new(true, reason);

    public static ConditionEvaluationResult Disabled(string? reason = null) => new(false, reason);
}
