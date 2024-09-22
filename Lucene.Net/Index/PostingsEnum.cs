using Lucene.Search;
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

namespace Lucene.Index;
public abstract class PostingsEnum : DocIdSetIterator
{
    /// <summary>
    /// Flag to pass to {@link TermsEnum#postings(PostingsEnum, int)} if you don't require per-document
    /// postings in the returned enum.
    /// </summary>
    public static readonly short NONE = 0;
    /// <summary>
    /// Flag to pass to {@link TermsEnum#postings(PostingsEnum, int)} if you require term frequencies
    /// in the returned enum.
    /// </summary>
    public static readonly short FREQS = 1 << 3;
    /// <summary>
    /// Flag to pass to {@link TermsEnum#postings(PostingsEnum, int)} if you require term positions in
    /// the returned enum.
    /// </summary>
    public static readonly short POSITIONS = (short)(FREQS | 1 << 4);
    /// <summary>
    /// Flag to pass to {@link TermsEnum#postings(PostingsEnum, int)} if you require offsets in the
    /// returned enum.
    /// </summary>
    public static readonly short OFFSETS = (short)(POSITIONS | 1 << 5);
    /// <summary>
    /// Flag to pass to {@link TermsEnum#postings(PostingsEnum, int)} if you require payloads in the
    /// returned enum.
    /// </summary>
    public static readonly short PAYLOADS = (short)(POSITIONS | 1 << 6);
    /// <summary>
    /// Flag to pass to {@link TermsEnum#postings(PostingsEnum, int)} to get positions, payloads and
    /// offsets in the returned enum
    /// </summary>
    public static readonly short ALL = (short)(OFFSETS | PAYLOADS);
    /// <summary>
    /// Returns true if the given feature is requested in the flags, false otherwise.
    /// </summary>
    public static bool FeatureRequested(int flags, short feature)
    {
        return (flags & feature) == feature;
    }

    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PostingsEnum()
    {
    }

    /// <summary>
    /// Returns term frequency in the current document, or 1 if the field was indexed with {@link
    /// IndexOptions#DOCS}. Do not call this before {@link #nextDoc} is first called, nor after {@link
    /// #nextDoc} returns {@link DocIdSetIterator#NO_MORE_DOCS}.
    /// 
    /// <p><b>NOTE:</b> if the {@link PostingsEnum} was obtain with {@link #NONE}, the result of this
    /// method is undefined.
    /// </summary>
    public abstract int Freq();
    /// <summary>
    /// Returns the next position, or -1 if positions were not indexed. Calling this more than {@link
    /// #freq()} times is undefined.
    /// </summary>
    public abstract int NextPosition();
    /// <summary>
    /// Returns start offset for the current position, or -1 if offsets were not indexed.
    /// </summary>
    public abstract int StartOffset();
    /// <summary>
    /// Returns end offset for the current position, or -1 if offsets were not indexed.
    /// </summary>
    public abstract int EndOffset();
    /// <summary>
    /// Returns the payload at this position, or null if no payload was indexed. You should not modify
    /// anything (neither members of the returned BytesRef nor bytes in the byte[]).
    /// </summary>
    public abstract BytesRef GetPayload();
    /// <summary>
    /// Fill a buffer of doc IDs and frequencies with some number of doc IDs and their corresponding
    /// frequencies, starting at the current doc ID, and ending before {@code upTo}. Because it starts
    /// on the current doc ID, it is illegal to call this method if the {@link #docID() current doc ID}
    /// is {@code -1}.
    /// 
    /// <p>An empty buffer after this method returns indicates that there are no postings left between
    /// the current doc ID and {@code upTo}.
    /// 
    /// <p>Implementations should ideally fill the buffer with a number of entries comprised between 8
    /// and a couple hundreds, to keep heap requirements contained, while still being large enough to
    /// enable operations on the buffer to auto-vectorize efficiently.
    /// 
    /// <p>The default implementation is provided below:
    /// 
    /// <pre><code class="language-java">
    /// int batchSize = 16; // arbitrary
    /// buffer.growNoCopy(batchSize);
    /// int size = 0;
    /// for (int doc = docID(); doc &lt; upTo &amp; &amp; size &lt; batchSize; doc = nextDoc()) {
    ///   buffer.docs[size] = doc;
    ///   buffer.freqs[size] = freq();
    ///   ++size;
    /// }
    /// buffer.size = size;
    /// </code></pre>
    /// 
    /// <p><b>NOTE</b>: The provided {@link DocAndFloatFeatureBuffer} should not hold references to
    /// internal data structures.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual void NextPostings(int upTo, DocAndFloatFeatureBuffer buffer)
    {
        // arbitrary
        int batchSize = 16;
        buffer.GrowNoCopy(batchSize);
        int size = 0;
        for (int doc = DocID(); doc < upTo && size < batchSize; doc = NextDoc())
        {
            buffer.docs[size] = doc;
            buffer.features[size] = Freq();
            ++size;
        }

        buffer.size = size;
    }
}