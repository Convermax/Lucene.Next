using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis;

/// <summary>
/// <para>
/// A <c>TokenStream</c> enumerates the sequence of tokens, either from <see cref="Lucene.Documents.Field"/>s of a
/// <see cref="Lucene.Documents.Document"/> or from query text.
/// </para>
/// <para>
/// This is an abstract class; concrete subclasses are:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="Tokenizer"/>, a <c>TokenStream</c> whose input is a Reader; and</description></item>
/// <item><description><see cref="TokenFilter"/>, a <c>TokenStream</c> whose input is another <c>TokenStream</c>.</description></item>
/// </list>
/// <para>
/// <c>TokenStream</c> extends <see cref="AttributeSource"/>, which provides access to all of the
/// token <see cref="IAttribute"/>s for the <c>TokenStream</c>. Note that only one instance per <see cref="AttributeImpl"/> is created and reused for every token. This approach reduces object creation and
/// allows local caching of references to the <see cref="AttributeImpl"/>s. See <c>IncrementToken()</c>
/// for further details.
/// </para>
/// <para>
/// <b>The workflow of the new <c>TokenStream</c> API is as follows:</b>
/// </para>
/// <list type="number">
/// <item><description>Instantiation of <c>TokenStream</c>/<see cref="TokenFilter"/>s which add/get attributes
///       to/from the <see cref="AttributeSource"/>.</description></item>
/// <item><description>The consumer calls <see cref="TokenStream.Reset()"/>.</description></item>
/// <item><description>The consumer retrieves attributes from the stream and stores local references to all
///       attributes it wants to access.</description></item>
/// <item><description>The consumer calls <c>IncrementToken()</c> until it returns false consuming the
///       attributes after each call.</description></item>
/// <item><description>The consumer calls <c>End()</c> so that any end-of-stream operations can be performed.</description></item>
/// <item><description>The consumer calls <c>Dispose()</c> to release any resource when finished using the <c>TokenStream</c>.</description></item>
/// </list>
/// <para>
/// To make sure that filters and consumers know which attributes are available, the attributes must
/// be added during instantiation. Filters and consumers are not required to check for availability
/// of attributes in <c>IncrementToken()</c>.
/// </para>
/// <para>
/// You can find some example code for the new API in the analysis package level Javadoc.
/// </para>
/// <para>
/// Sometimes it is desirable to capture a current state of a <c>TokenStream</c>, e.g., for
/// buffering purposes (see <see cref="CachingTokenFilter"/>, TeeSinkTokenFilter). For this usecase <c>AttributeSource.CaptureState</c> and <c>AttributeSource.RestoreState</c> can be used.
/// </para>
/// <para>
/// The <c>TokenStream</c>-API in Lucene is based on the decorator pattern. Therefore all
/// non-abstract subclasses must be final or have at least a final implementation of <c>IncrementToken</c>! This is checked when Java assertions are enabled.
/// </para>
/// </summary>
public abstract class TokenStream : AttributeSource, IDisposable
{
    /// <summary>
    /// Default <see cref="AttributeFactory"/> instance that should be used for TokenStreams.
    /// </summary>
    public static readonly AttributeFactory DEFAULT_TOKEN_ATTRIBUTE_FACTORY = AttributeFactory.GetStaticImplementation<PackedTokenAttributeImpl>(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY, typeof(PackedTokenAttributeImpl));
    /// <summary>
    /// A TokenStream using the default attribute factory.
    /// </summary>
    protected TokenStream() : base(DEFAULT_TOKEN_ATTRIBUTE_FACTORY)
    {
        if (Asserts.Enabled && !AssertFinal())
            throw new InvalidOperationException("AssertFinal()");
    }

    /// <summary>
    /// A TokenStream that uses the same attributes as the supplied one.
    /// </summary>
    protected TokenStream(AttributeSource input) : base(input)
    {
        if (Asserts.Enabled && !AssertFinal())
            throw new InvalidOperationException("AssertFinal()");
    }

    /// <summary>
    /// A TokenStream using the supplied AttributeFactory for creating new <see cref="IAttribute"/> instances.
    /// </summary>
    protected TokenStream(AttributeFactory factory) : base(factory)
    {
        if (Asserts.Enabled && !AssertFinal())
            throw new InvalidOperationException("AssertFinal()");
    }

    private bool AssertFinal()
    {
        try
        {
            Type clazz = GetType();
            if (!clazz.DesiredAssertionStatus())
                return true;
            if (Asserts.Enabled && !(clazz.IsAnonymousClass() || (clazz.IsSealed && (!clazz.IsPublic || clazz.IsNestedPrivate)) || clazz.GetMethod("IncrementToken").IsFinal))
                throw new InvalidOperationException("TokenStream implementation classes or at least their incrementToken() implementation must be final");
            return true;
        }
        catch (NoSuchMethodException)
        {
            return false;
        }
    }

    /// <summary>
    /// <para>
    /// Consumers (i.e., <see cref="Lucene.Index.IndexWriter"/>) use this method to advance the stream to the next token.
    /// Implementing classes must implement this method and update the appropriate <see cref="AttributeImpl"/>s with the attributes of the next token.
    /// </para>
    /// <para>
    /// The producer must make no assumptions about the attributes after the method has been
    /// returned: the caller may arbitrarily change it. If the producer needs to preserve the state for
    /// subsequent calls, it can use <c>CaptureState</c> to create a copy of the current attribute
    /// state.
    /// </para>
    /// <para>
    /// This method is called for every token of a document, so an efficient implementation is
    /// crucial for good performance. To avoid calls to <c>AddAttribute(Type)</c> and <c>GetAttribute(Type)</c>, references to all <see cref="AttributeImpl"/>s that this stream uses should be
    /// retrieved during instantiation.
    /// </para>
    /// <para>
    /// To ensure that filters and consumers know which attributes are available, the attributes
    /// must be added during instantiation. Filters and consumers are not required to check for
    /// availability of attributes in <see cref="IncrementToken()"/>.
    /// </para>
    /// </summary>
    /// <returns>false for end of stream; true otherwise</returns>
    public abstract bool IncrementToken();
    /// <summary>
    /// <para>
    /// This method is called by the consumer after the last token has been consumed, after <see cref="IncrementToken()"/> returned <c>false</c> (using the new <c>TokenStream</c> API).
    /// Streams implementing the old API should upgrade to use this feature.
    /// </para>
    /// <para>
    /// This method can be used to perform any end-of-stream operations, such as setting the final
    /// offset of a stream. The final offset of a stream might differ from the offset of the last token
    /// eg in case one or more whitespaces followed after the last token, but a WhitespaceTokenizer was
    /// used.
    /// </para>
    /// <para>
    /// Additionally any skipped positions (such as those removed by a stopfilter) can be applied to
    /// the position increment, or any adjustment of other attributes where the end-of-stream value may
    /// be important.
    /// </para>
    /// <para>
    /// If you override this method, always call <c>super.end()</c>.
    /// </para>
    /// </summary>
    /// <exception cref="IOException">If an I/O error occurs</exception>
    public virtual void End()
    {
        // LUCENE-3849: don't consume dirty atts
        EndAttributes();
    }

    /// <summary>
    /// <para>
    /// This method is called by a consumer before it begins consumption using <see cref="IncrementToken()"/>.
    /// </para>
    /// <para>
    /// Resets this stream to a clean state. Stateful implementations must implement this method so
    /// that they can be reused, just as if they had been created fresh.
    /// </para>
    /// <para>
    /// If you override this method, always call <c>super.reset()</c>, otherwise some internal
    /// state will not be correctly reset (e.g., <see cref="Tokenizer"/> will throw <see cref="InvalidOperationException"/> on further usage).
    /// </para>
    /// </summary>
    public virtual void Reset()
    {
    }

    /// <summary>
    /// <para>
    /// Releases resources associated with this stream.
    /// </para>
    /// <para>
    /// If you override this method, always call <c>super.close()</c>, otherwise some internal
    /// state will not be correctly reset (e.g., <see cref="Tokenizer"/> will throw <see cref="InvalidOperationException"/> on reuse).
    /// </para>
    /// </summary>
    public virtual void Dispose()
    {
    }
}
