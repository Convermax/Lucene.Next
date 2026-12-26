using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.Highlight;

/// <summary>
/// This TokenFilter limits the number of tokens while indexing by adding up the current offset.
/// </summary>
public sealed class OffsetLimitTokenFilter : TokenFilter
{
    private int offsetCount;
    private IOffsetAttribute offsetAttrib;
    private int offsetLimit;

    public OffsetLimitTokenFilter(TokenStream input, int offsetLimit) : base(input)
    {
        offsetAttrib = GetAttribute<IOffsetAttribute>();
        this.offsetLimit = offsetLimit;
    }

    public override bool IncrementToken()
    {
        if (offsetCount < offsetLimit && input.IncrementToken())
        {
            int offsetLength = offsetAttrib.EndOffset - offsetAttrib.StartOffset;
            offsetCount += offsetLength;
            return true;
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();
        offsetCount = 0;
    }
}
