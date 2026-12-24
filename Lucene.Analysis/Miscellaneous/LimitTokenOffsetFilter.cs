using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

public sealed class LimitTokenOffsetFilter : TokenFilter
{
    private readonly OffsetAttribute offsetAttrib;
    private int maxStartOffset;
    private readonly bool consumeAllTokens;
    // some day we may limit by end offset too but no need right now
    /// <summary>
    /// Lets all tokens pass through until it sees one with a start offset &lt;= {@code maxStartOffset}
    /// which won't pass and ends the stream. It won't consume any tokens afterwards.
    /// </summary>
    /// <param name = "maxStartOffset">the maximum start offset allowed</param>
    public LimitTokenOffsetFilter(TokenStream input, int maxStartOffset) : this(input, maxStartOffset, false)
    {
    }

    public LimitTokenOffsetFilter(TokenStream input, int maxStartOffset, bool consumeAllTokens) : base(input)
    {
        offsetAttrib = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        if (maxStartOffset < 0)
        {
            throw new ArgumentException("maxStartOffset must be >= zero");
        }

        this.maxStartOffset = maxStartOffset;
        this.consumeAllTokens = consumeAllTokens;
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        if (offsetAttrib.StartOffset() <= maxStartOffset)
        {
            return true;
        }

        if (consumeAllTokens)
        {
            while (input.IncrementToken())
            {
            }
        }

        return false;
    }
}
