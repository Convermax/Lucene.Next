using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// A TokenFilter is a TokenStream whose input is another TokenStream.
/// </para>
/// <para>
/// This is an abstract class; subclasses must override <c>IncrementToken()</c>.
/// </para>
/// </summary>
/// <seealso cref="TokenStream"/>
public abstract class TokenFilter : TokenStream, IUnwrappable<TokenStream>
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
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The default implementation chains the call to the input TokenStream, so be sure
    /// to call <c>super.end()</c> first when overriding this method.
    /// </para>
    /// </summary>
    public override void End()
    {
        input.End();
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The default implementation chains the call to the input TokenStream, so be sure
    /// to call <c>super.close()</c> when overriding this method.
    /// </para>
    /// </summary>
    public override void Dispose()
    {
        input.Dispose();
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The default implementation chains the call to the input TokenStream, so be sure
    /// to call <c>super.reset()</c> when overriding this method.
    /// </para>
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
