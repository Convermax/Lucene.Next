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

namespace Lucene.Search;
public abstract class DocIdStream
{
    /// <summary>
    /// Sole constructor, for invocation by sub classes.
    /// </summary>
    protected DocIdStream()
    {
    }

    /// <summary>
    /// Iterate over doc IDs contained in this stream in order, calling the given {@link IOIntConsumer}
    /// on them. This is a terminal operation.
    /// </summary>
    public virtual void ForEach(IOIntConsumer consumer)
    {
        ForEach(DocIdSetIterator.NO_MORE_DOCS, consumer);
    }

    /// <summary>
    /// Iterate over doc IDs contained in this doc ID stream up to the given {@code upTo} exclusive,
    /// calling the given {@link IOIntConsumer} on them. It is not possible to iterate these doc IDs
    /// again later on.
    /// </summary>
    public abstract void ForEach(int upTo, IOIntConsumer consumer);
    /// <summary>
    /// Count the number of entries in this stream. This is a terminal operation.
    /// </summary>
    public virtual int Count()
    {
        return Count(DocIdSetIterator.NO_MORE_DOCS);
    }

    /// <summary>
    /// Count the number of doc IDs in this stream that are below the given {@code upTo}. These doc IDs
    /// may not be consumed again later.
    /// </summary>
     // Note: it's abstract rather than having a default impl that delegates to #forEach because doing
    // so would defeat the purpose of collecting hits via a DocIdStream.
    public abstract int Count(int upTo);
    /// <summary>
    /// Copy some matching doc IDs into the provided array and return the number of copied elements. A
    /// return value of {@code 0} indicates that there are no remaining doc IDs. The given array must
    /// not be empty.
    /// </summary>
    public virtual int IntoArray(int[] array)
    {
        return IntoArray(DocIdSetIterator.NO_MORE_DOCS, array);
    }

    /// <summary>
    /// Copy some matching doc IDs under {@code upTo} (exclusive) into the provided array and return
    /// the number of copied elements. A return value of {@code 0} indicates that there are no matching
    /// doc IDs under {@code upTo} anymore. The given array must not be empty.
    /// </summary>
    public abstract int IntoArray(int upTo, int[] array);
    /// <summary>
    /// Load doc IDs below {@code upTo} into the provided bit set.
    /// </summary>
    /// <param name = "upTo">exclusive upper bound of doc IDs to load</param>
    /// <param name = "bitSet">the bit set to fill</param>
    /// <param name = "offset">subtracted from doc id before setting bits</param>
    public virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        ForEach(upTo, doc => bitSet.Set(doc - offset));
    }

    /// <summary>
    /// Return {@code true} if this stream may have remaining doc IDs. This must eventually return
    /// {@code false} when the stream is exhausted.
    /// </summary>
    public abstract bool MayHaveRemaining();

    /// <summary>
    /// Return a new stream that is positioned at the same point as this stream and returns the same
    /// remaining doc IDs, or {@code null} if this stream doesn't support forking. The returned stream
    /// and this stream can then be consumed independently: consuming one doesn't advance the other.
    ///
    /// <p>A forked stream is only valid as long as this stream is valid, typically until the enclosing
    /// call to {@link LeafCollector#collect(DocIdStream)} returns.
    ///
    /// <p>This is useful for collectors that delegate to multiple collectors, such as {@link
    /// MultiCollector}, so that every delegate can consume doc IDs in bulk. Implementations should
    /// only override this method if they can fork cheaply, typically without copying doc IDs.
    ///
    /// <p>The default implementation returns {@code null}.
    /// </summary>
    public virtual DocIdStream Fork()
    {
        return null;
    }
}