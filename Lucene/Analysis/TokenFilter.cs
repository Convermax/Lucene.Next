using Lucene.Util;

namespace Lucene.Analysis;
public abstract class TokenFilter : TokenStream, Unwrappable<TokenStream>
{
    /// <summary>
    /// The source of tokens for this filter.
    /// </summary>
    protected readonly TokenStream input;
    /// <summary>
    /// Construct a token stream filtering the given input.
    /// </summary>
    protected TokenFilter(TokenStream input) : base(input)
    {
        this.input = input;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p><b>NOTE:</b> The default implementation chains the call to the input TokenStream, so be sure
    /// to call <code>super.end()</code> first when overriding this method.
    /// </summary>
    public override void End()
    {
        input.End();
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p><b>NOTE:</b> The default implementation chains the call to the input TokenStream, so be sure
    /// to call <code>super.close()</code> when overriding this method.
    /// </summary>
    public override void Dispose()
    {
        input.Dispose();
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p><b>NOTE:</b> The default implementation chains the call to the input TokenStream, so be sure
    /// to call <code>super.reset()</code> when overriding this method.
    /// </summary>
    public override void Reset()
    {
        input.Reset();
    }

    public virtual TokenStream Unwrap()
    {
        return input;
    }
}