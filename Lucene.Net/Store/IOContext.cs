using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Store;
public record IOContext(Context context, MergeInfo mergeInfo, FlushInfo flushInfo, ReadAdvice readAdvice)
{
    /// <summary>
    /// Context is a enumerator which specifies the context in which the Directory is being used for.
    /// </summary>
    public enum Context
    {
        /// <summary>
        /// Context for reads and writes that are associated with a merge.
        /// </summary>
        MERGE,
        /// <summary>
        /// Context for writes that are associated with a segment flush.
        /// </summary>
        FLUSH,
        /// <summary>
        /// Default context, can be used for reading or writing.
        /// </summary>
        DEFAULT
    }

    /// <summary>
    /// A default context for normal reads/writes. Use {@link #withReadAdvice(ReadAdvice)} to specify
    /// another {@link ReadAdvice}.
    /// 
    /// <p>It will use {@link ReadAdvice#RANDOM} by default, unless set by system property {@code
    /// org.apache.lucene.store.defaultReadAdvice}.
    /// </summary>
    public static readonly Org.Apache.Lucene.Store.IOContext DEFAULT = new Org.Apache.Lucene.Store.IOContext(Constants.DEFAULT_READADVICE);
    /// <summary>
    /// A default context for reads with {@link ReadAdvice#SEQUENTIAL}.
    /// 
    /// <p>This context should only be used when the read operations will be performed in the same
    /// thread as the thread that opens the underlying storage.
    /// </summary>
    public static readonly Org.Apache.Lucene.Store.IOContext READONCE = new Org.Apache.Lucene.Store.IOContext(ReadAdvice.SEQUENTIAL);
    public IOContext()
    {
        Objects.RequireNonNull(context, "context must not be null");
        Objects.RequireNonNull(readAdvice, "readAdvice must not be null");
        switch (context)
        {
            case MERGE:
                Objects.RequireNonNull(mergeInfo, "mergeInfo must not be null if context is MERGE");
            case FLUSH:
                Objects.RequireNonNull(flushInfo, "flushInfo must not be null if context is FLUSH");
        }

        if ((context == Context.FLUSH || context == Context.MERGE) && readAdvice != ReadAdvice.SEQUENTIAL)
        {
            throw new ArgumentException("The FLUSH and MERGE contexts must use the SEQUENTIAL read access advice");
        }
    }

    /// <summary>
    /// Creates a default {@link IOContext} for reading/writing with the given {@link ReadAdvice}
    /// </summary>
    private IOContext(ReadAdvice accessAdvice) : this(Context.DEFAULT, null, null, accessAdvice)
    {
    }

    /// <summary>
    /// Creates an {@link IOContext} for flushing.
    /// </summary>
    public IOContext(FlushInfo flushInfo) : this(Context.FLUSH, null, flushInfo, ReadAdvice.SEQUENTIAL)
    {
    }

    /// <summary>
    /// Creates an {@link IOContext} for merging.
    /// </summary>
    public IOContext(MergeInfo mergeInfo) : this(Context.MERGE, mergeInfo, null, ReadAdvice.SEQUENTIAL)
    {
    }

    private static readonly Org.Apache.Lucene.Store.IOContext[] READADVICE_TO_IOCONTEXT = DummyArrays.Stream(ReadAdvice.Values()).Map(Org.Apache.Lucene.Store.IOContext.New()).ToArray<IOContext[]>();
    /// <summary>
    /// Return an updated {@link IOContext} that has the provided {@link ReadAdvice} if the {@link
    /// Context} is a {@link Context#DEFAULT} context, otherwise return this existing instance. This
    /// helps preserve a {@link ReadAdvice#SEQUENTIAL} advice for merging, which is always the right
    /// choice, while allowing {@link IndexInput}s open for searching to use arbitrary {@link
    /// ReadAdvice}s.
    /// </summary>
    public virtual Org.Apache.Lucene.Store.IOContext WithReadAdvice(ReadAdvice advice)
    {
        if (context == Context.DEFAULT)
        {
            return READADVICE_TO_IOCONTEXT[advice.Ordinal()];
        }
        else
        {
            return this;
        }
    }
}