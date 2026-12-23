using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis;
public abstract class TokenStream : AttributeSource, IDisposable
{
    /// <summary>
    /// Default {@link AttributeFactory} instance that should be used for TokenStreams.
    /// </summary>
    public static readonly AttributeFactory DEFAULT_TOKEN_ATTRIBUTE_FACTORY = AttributeFactory.GetStaticImplementation<PackedTokenAttributeImpl>(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY, typeof(PackedTokenAttributeImpl));
    /// <summary>
    /// A TokenStream using the default attribute factory.
    /// </summary>
    protected TokenStream() : base(DEFAULT_TOKEN_ATTRIBUTE_FACTORY)
    {
        if (Asserts.Enabled && !(AssertFinal()))
            throw new InvalidOperationException("AssertFinal()");
    }

    /// <summary>
    /// A TokenStream that uses the same attributes as the supplied one.
    /// </summary>
    protected TokenStream(AttributeSource input) : base(input)
    {
        if (Asserts.Enabled && !(AssertFinal()))
            throw new InvalidOperationException("AssertFinal()");
    }

    /// <summary>
    /// A TokenStream using the supplied AttributeFactory for creating new {@link Attribute} instances.
    /// </summary>
    protected TokenStream(AttributeFactory factory) : base(factory)
    {
        if (Asserts.Enabled && !(AssertFinal()))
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
        catch (NoSuchMethodException _)
        {
            return false;
        }
    }

    /// <summary>
    /// Consumers (i.e., {@link IndexWriter}) use this method to advance the stream to the next token.
    /// Implementing classes must implement this method and update the appropriate {@link
    /// AttributeImpl}s with the attributes of the next token.
    /// 
    /// <p>The producer must make no assumptions about the attributes after the method has been
    /// returned: the caller may arbitrarily change it. If the producer needs to preserve the state for
    /// subsequent calls, it can use {@link #captureState} to create a copy of the current attribute
    /// state.
    /// 
    /// <p>This method is called for every token of a document, so an efficient implementation is
    /// crucial for good performance. To avoid calls to {@link #addAttribute(Class)} and {@link
    /// #getAttribute(Class)}, references to all {@link AttributeImpl}s that this stream uses should be
    /// retrieved during instantiation.
    /// 
    /// <p>To ensure that filters and consumers know which attributes are available, the attributes
    /// must be added during instantiation. Filters and consumers are not required to check for
    /// availability of attributes in {@link #incrementToken()}.
    /// </summary>
    /// <returns>false for end of stream; true otherwise</returns>
    public abstract bool IncrementToken();
    /// <summary>
    /// This method is called by the consumer after the last token has been consumed, after {@link
    /// #incrementToken()} returned <code>false</code> (using the new <code>TokenStream</code> API).
    /// Streams implementing the old API should upgrade to use this feature.
    /// 
    /// <p>This method can be used to perform any end-of-stream operations, such as setting the final
    /// offset of a stream. The final offset of a stream might differ from the offset of the last token
    /// eg in case one or more whitespaces followed after the last token, but a WhitespaceTokenizer was
    /// used.
    /// 
    /// <p>Additionally any skipped positions (such as those removed by a stopfilter) can be applied to
    /// the position increment, or any adjustment of other attributes where the end-of-stream value may
    /// be important.
    /// 
    /// <p>If you override this method, always call {@code super.end()}.
    /// </summary>
    /// <exception cref = "IOException">If an I/O error occurs</exception>
    public virtual void End()
    {
        // LUCENE-3849: don't consume dirty atts
        EndAttributes();
    }

    /// <summary>
    /// This method is called by a consumer before it begins consumption using {@link
    /// #incrementToken()}.
    /// 
    /// <p>Resets this stream to a clean state. Stateful implementations must implement this method so
    /// that they can be reused, just as if they had been created fresh.
    /// 
    /// <p>If you override this method, always call {@code super.reset()}, otherwise some internal
    /// state will not be correctly reset (e.g., {@link Tokenizer} will throw {@link
    /// IllegalStateException} on further usage).
    /// </summary>
    public virtual void Reset()
    {
    }

    /// <summary>
    /// Releases resources associated with this stream.
    /// 
    /// <p>If you override this method, always call {@code super.close()}, otherwise some internal
    /// state will not be correctly reset (e.g., {@link Tokenizer} will throw {@link
    /// IllegalStateException} on reuse).
    /// </summary>
    public virtual void Dispose()
    {
    }
}