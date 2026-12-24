using J2N;

namespace Lucene.Analysis.Miscellaneous;

public sealed class LimitTokenCountAnalyzer : AnalyzerWrapper
{
    private readonly Analyzer @delegate;
    private readonly int maxTokenCount;
    private readonly bool consumeAllTokens;
    /// <summary>
    /// Build an analyzer that limits the maximum number of tokens per field. This analyzer will not
    /// consume any tokens beyond the maxTokenCount limit
    /// </summary>
    /// <remarks>@see#LimitTokenCountAnalyzer(Analyzer,int,boolean)</remarks>
    public LimitTokenCountAnalyzer(Analyzer @delegate, int maxTokenCount) : this(@delegate, maxTokenCount, false)
    {
    }

    /// <summary>
    /// Build an analyzer that limits the maximum number of tokens per field.
    /// </summary>
    /// <param name = "delegate">the analyzer to wrap</param>
    /// <param name = "maxTokenCount">max number of tokens to produce</param>
    /// <param name = "consumeAllTokens">whether all tokens from the delegate should be consumed even if
    ///     maxTokenCount is reached.</param>
    public LimitTokenCountAnalyzer(Analyzer @delegate, int maxTokenCount, bool consumeAllTokens) : base(@delegate.GetReuseStrategy())
    {
        this.@delegate = @delegate;
        this.maxTokenCount = maxTokenCount;
        this.consumeAllTokens = consumeAllTokens;
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        return @delegate;
    }

    protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        return new TokenStreamComponents(components.GetSource(), new LimitTokenCountFilter(components.GetTokenStream(), maxTokenCount, consumeAllTokens));
    }

    public override string ToString()
    {
        return "LimitTokenCountAnalyzer(" + @delegate.ToString() + ", maxTokenCount=" + maxTokenCount + ", consumeAllTokens=" + JavaText.Format(consumeAllTokens) + ")";
    }
}
