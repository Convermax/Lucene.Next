using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// This TokenFilter limits its emitted tokens to those with positions that are not greater than the
/// configured limit.
/// </para>
/// <para>
/// By default, this filter ignores any tokens in the wrapped <c>TokenStream</c> once the limit
/// has been exceeded, which can result in <c>reset()</c> being called prior to <c>incrementToken()</c> returning <c>false</c>. For most <c>TokenStream</c> implementations this
/// should be acceptable, and faster then consuming the full stream. If you are wrapping a <c>TokenStream</c> which requires that the full stream of tokens be exhausted in order to function
/// properly, use the consumeAllTokens
/// option.
/// </para>
/// </summary>
public sealed class LimitTokenPositionFilter : TokenFilter
{
    private readonly int maxTokenPosition;
    private readonly bool consumeAllTokens;
    private int tokenPosition = 0;
    private bool exhausted = false;
    private readonly IPositionIncrementAttribute posIncAtt;
    /// <summary>
    /// Build a filter that only accepts tokens up to and including the given maximum position. This
    /// filter will not consume any tokens with position greater than the maxTokenPosition limit.
    /// </summary>
    /// <param name="in">the stream to wrap</param>
    /// <param name="maxTokenPosition">max position of tokens to produce (1st token always has position 1)</param>
    /// <seealso cref="LimitTokenPositionFilter(TokenStream, int, bool)"/>
    public LimitTokenPositionFilter(TokenStream @in, int maxTokenPosition) : this(@in, maxTokenPosition, false)
    {
    }

    /// <summary>
    /// Build a filter that limits the maximum position of tokens to emit.
    /// </summary>
    /// <param name = "in">the stream to wrap</param>
    /// <param name = "maxTokenPosition">max position of tokens to produce (1st token always has position 1)</param>
    /// <param name = "consumeAllTokens">whether all tokens from the wrapped input stream must be consumed even
    ///     if maxTokenPosition is exceeded.</param>
    public LimitTokenPositionFilter(TokenStream @in, int maxTokenPosition, bool consumeAllTokens) : base(@in)
    {
        posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        if (maxTokenPosition < 1)
        {
            throw new ArgumentException("maxTokenPosition must be greater than zero");
        }

        this.maxTokenPosition = maxTokenPosition;
        this.consumeAllTokens = consumeAllTokens;
    }

    public override bool IncrementToken()
    {
        if (exhausted)
        {
            return false;
        }

        if (input.IncrementToken())
        {
            tokenPosition += posIncAtt.GetPositionIncrement();
            if (tokenPosition <= maxTokenPosition)
            {
                return true;
            }
            else
            {
                while (consumeAllTokens && input.IncrementToken())
                {
                }

                exhausted = true;
                return false;
            }
        }
        else
        {
            exhausted = true;
            return false;
        }
    }

    public override void Reset()
    {
        base.Reset();
        tokenPosition = 0;
        exhausted = false;
    }
}
