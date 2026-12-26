using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;

namespace Lucene.Search.Highlight;

/// <summary>
/// This is a simplified version of org.apache.lucene.analysis.miscellaneous.LimitTokenOffsetFilter
/// to prevent a dependency on analysis-common.jar.
/// </summary>
internal sealed class LimitTokenOffsetFilter : TokenFilter
{
    private readonly IOffsetAttribute offsetAttrib;
    private int maxStartOffset;

    internal LimitTokenOffsetFilter(TokenStream input, int maxStartOffset) : base(input)
    {
        offsetAttrib = AddAttribute<IOffsetAttribute>();
        if (maxStartOffset < 0)
        {
            throw new ArgumentException("maxStartOffset must be >= zero");
        }

        this.maxStartOffset = maxStartOffset;
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        if (offsetAttrib.StartOffset <= maxStartOffset)
        {
            return true;
        }

        return false;
    }
}
