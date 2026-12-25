using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Lets all tokens pass through until it sees one with a start offset &lt;= a configured limit,
/// which won't pass and ends the stream. This can be useful to limit highlighting, for example.
/// </para>
/// <para>
/// By default, this filter ignores any tokens in the wrapped <c>TokenStream</c> once the limit
/// has been exceeded, which can result in <c>reset()</c> being called prior to <c>incrementToken()</c> returning <c>false</c>. For most <c>TokenStream</c> implementations this
/// should be acceptable, and faster then consuming the full stream. If you are wrapping a <c>TokenStream</c> which requires that the full stream of tokens be exhausted in order to function
/// properly, use the <c>LimitTokenOffsetFilter(TokenStream, int, bool)</c> option.
/// </para>
/// </summary>
public sealed class LimitTokenOffsetFilter : TokenFilter
{
    private readonly IOffsetAttribute offsetAttrib;
    private int maxStartOffset;
    private readonly bool consumeAllTokens;
    // some day we may limit by end offset too but no need right now
    /// <summary>
    /// Lets all tokens pass through until it sees one with a start offset &lt;= <c>maxStartOffset</c>
    /// which won't pass and ends the stream. It won't consume any tokens afterwards.
    /// </summary>
    /// <param name="maxStartOffset">the maximum start offset allowed</param>
    public LimitTokenOffsetFilter(TokenStream input, int maxStartOffset) : this(input, maxStartOffset, false)
    {
    }

    public LimitTokenOffsetFilter(TokenStream input, int maxStartOffset, bool consumeAllTokens) : base(input)
    {
        offsetAttrib = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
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
