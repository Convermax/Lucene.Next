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
    /// Return {@code true} if this stream may have remaining doc IDs. This must eventually return
    /// {@code false} when the stream is exhausted.
    /// </summary>
    public abstract bool MayHaveRemaining();
}