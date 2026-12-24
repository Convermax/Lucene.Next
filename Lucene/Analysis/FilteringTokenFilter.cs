using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis;

public abstract class FilteringTokenFilter : TokenFilter
{
    private readonly PositionIncrementAttribute posIncrAtt;
    private int skippedPositions;
    /// <summary>
    /// Create a new {@link FilteringTokenFilter}.
    /// </summary>
    /// <param name = "in">the {@link TokenStream} to consume</param>
    public FilteringTokenFilter(TokenStream @in) : base(@in)
    {
        posIncrAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
    }

    /// <summary>
    /// Override this method and return if the current input token should be returned by {@link
    /// #incrementToken}.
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
