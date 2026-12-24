namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// This TokenFilter limits the number of tokens while indexing. It is a replacement for the maximum
/// field length setting inside <c>Lucene.Index.IndexWriter</c>.
/// </para>
/// <para>
/// By default, this filter ignores any tokens in the wrapped <c>TokenStream</c> once the limit
/// has been reached, which can result in <c>reset()</c> being called prior to <c>incrementToken()</c> returning <c>false</c>. For most <c>TokenStream</c> implementations this
/// should be acceptable, and faster then consuming the full stream. If you are wrapping a <c>TokenStream</c> which requires that the full stream of tokens be exhausted in order to function
/// properly, use the consumeAllTokens
/// option.
/// </para>
/// </summary>
public sealed class LimitTokenCountFilter : TokenFilter
{
    private readonly int maxTokenCount;
    private readonly bool consumeAllTokens;
    private int tokenCount = 0;
    private bool exhausted = false;
    /// <summary>
    /// Build a filter that only accepts tokens up to a maximum number. This filter will not consume
    /// any tokens beyond the maxTokenCount limit
    /// </summary>
    /// <seealso cref="LimitTokenCountFilter(TokenStream, int, bool)"/>
    public LimitTokenCountFilter(TokenStream @in, int maxTokenCount) : this(@in, maxTokenCount, false)
    {
    }

    /// <summary>
    /// Build an filter that limits the maximum number of tokens per field.
    /// </summary>
    /// <param name = "in">the stream to wrap</param>
    /// <param name = "maxTokenCount">max number of tokens to produce</param>
    /// <param name = "consumeAllTokens">whether all tokens from the input must be consumed even if
    ///     maxTokenCount is reached.</param>
    public LimitTokenCountFilter(TokenStream @in, int maxTokenCount, bool consumeAllTokens) : base(@in)
    {
        if (maxTokenCount < 1)
        {
            throw new ArgumentException("maxTokenCount must be greater than zero");
        }

        this.maxTokenCount = maxTokenCount;
        this.consumeAllTokens = consumeAllTokens;
    }

    public override bool IncrementToken()
    {
        if (exhausted)
        {
            return false;
        }
        else if (tokenCount < maxTokenCount)
        {
            if (input.IncrementToken())
            {
                tokenCount++;
                return true;
            }
            else
            {
                exhausted = true;
                return false;
            }
        }
        else
        {
            while (consumeAllTokens && input.IncrementToken())
            {
            }

            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        tokenCount = 0;
        exhausted = false;
    }
}
