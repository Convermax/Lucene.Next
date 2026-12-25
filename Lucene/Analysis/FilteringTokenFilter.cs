using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis;

/// <summary>
/// Abstract base class for TokenFilters that may remove tokens. You have to implement <c>Accept</c> and return a boolean if the current token should be preserved. <c>IncrementToken</c>
/// uses this method to decide if a token should be passed to the caller.
/// </summary>
public abstract class FilteringTokenFilter : TokenFilter
{
    private readonly IPositionIncrementAttribute posIncrAtt;
    private int skippedPositions;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.FilteringTokenFilter"/>.
    /// </summary>
    /// <param name="in">the <see cref="Lucene.Analysis.TokenStream"/> to consume</param>
    public FilteringTokenFilter(TokenStream @in) : base(@in)
    {
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
    }

    /// <summary>
    /// Override this method and return if the current input token should be returned by <see cref="IncrementToken"/>.
    /// </summary>
    protected abstract bool Accept();
    public override bool IncrementToken()
    {
        skippedPositions = 0;
        while (input.IncrementToken())
        {
            if (Accept())
            {
                if (skippedPositions != 0)
                {
                    posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
                }

                return true;
            }

            skippedPositions += posIncrAtt.GetPositionIncrement();
        }

        // reached EOS -- return false
        return false;
    }

    public override void Reset()
    {
        base.Reset();
        skippedPositions = 0;
    }

    public override void End()
    {
        base.End();
        posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
    }
}
