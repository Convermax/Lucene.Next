using Lucene.Analysis;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// An analyzer for tests that has a predefined offset and position gap.
/// </summary>
internal class AnalyzerWithGaps : DelegatingAnalyzerWrapper
{
    private readonly Analyzer @delegate;
    private readonly int offsetGap;
    private readonly int positionGap;

    internal AnalyzerWithGaps(int offsetGap, int positionGap, Analyzer @delegate) : base(@delegate.ReuseStrategy)
    {
        this.@delegate = @delegate;
        this.offsetGap = offsetGap;
        this.positionGap = positionGap;
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        return @delegate;
    }

    public override int GetOffsetGap(string fieldName)
    {
        return offsetGap;
    }

    public override int GetPositionIncrementGap(string fieldName)
    {
        return positionGap;
    }
}
