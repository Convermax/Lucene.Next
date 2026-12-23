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

namespace Lucene.Store;
public interface IOContext
{
    /// <summary>
    /// Context is an enumerator which specifies the context in which the Directory is being used.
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
    /// Implemented by classes that can specify hints on how the file will be used
    /// </summary>
    public interface FileOpenHint
    {
    }

    /// <summary>
    /// A default context for normal reads/writes. Use {@link #withHints} to specify additional
    /// information on how the file is to be used.
    /// 
    /// <p>It will use {@link ReadAdvice#RANDOM} by default, unless set by system property {@code
    /// lucene.store.defaultReadAdvice}.
    /// </summary>
    public static readonly Lucene.Store.IOContext DEFAULT = new DefaultIOContext();
    /// <summary>
    /// A default context for reads with {@link ReadAdvice#SEQUENTIAL}.
    /// 
    /// <p>This context should only be used when the read operations will be performed in the same
    /// thread as the thread that opens the underlying storage.
    /// </summary>
    public static readonly Lucene.Store.IOContext READONCE = new DefaultIOContext(DataAccessHint.SEQUENTIAL, ReadOnceHint.INSTANCE);
    /// <summary>
    /// Returns an {@link IOContext} for merging with the specified {@link MergeInfo}
    /// </summary>
    static Lucene.Store.IOContext Merge(MergeInfo mergeInfo)
    {
        Objects.RequireNonNull(mergeInfo);
        return new AnonymousLuceneStoreIOContext(mergeInfo);
    }

    class AnonymousLuceneStoreIOContext : IOContext
    {
        private MergeInfo mergeInfo;

        public AnonymousLuceneStoreIOContext(MergeInfo mergeInfo)
        {
            this.mergeInfo = mergeInfo;
        }

        public Context DoContext()
        {
            return Context.MERGE;
        }

        public MergeInfo MergeInfo()
        {
            return mergeInfo;
        }

        public FlushInfo FlushInfo()
        {
            return null;
        }

        public ISet<object> Hints()
        {
            return Collections.EmptySet<object>();
        }

        public IOContext WithHints(params object[] hints)
        {
            return this;
        }

    }

    /// <summary>
    /// Returns an {@link IOContext} for flushing with the specified {@link FlushInfo}
    /// </summary>
    static Lucene.Store.IOContext Flush(FlushInfo flushInfo)
    {
        Objects.RequireNonNull(flushInfo);
        return new AnonymousLuceneStoreIOContext1(flushInfo);
    }

    class AnonymousLuceneStoreIOContext1 : IOContext
    {
        private FlushInfo flushInfo;

        public AnonymousLuceneStoreIOContext1(FlushInfo flushInfo)
        {
            this.flushInfo = flushInfo;
        }

        public Context DoContext()
        {
            return Context.FLUSH;
        }

        public MergeInfo MergeInfo()
        {
            return null;
        }

        public FlushInfo FlushInfo()
        {
            return flushInfo;
        }

        public ISet<object> Hints()
        {
            return Collections.EmptySet<object>();
        }

        public IOContext WithHints(params object[] hints)
        {
            return this;
        }

    }

    /// <summary>
    /// The {@link Context} this context is for
    /// </summary>
    Context DoContext();
    /// <summary>
    /// Merge info, if {@link #context()} is {@link Context#MERGE}
    /// </summary>
    MergeInfo MergeInfo();
    /// <summary>
    /// Flush info, if {@link #context()} is {@link Context#FLUSH}
    /// </summary>
    FlushInfo FlushInfo();
    /// <summary>
    /// Any hints on how the file will be opened
    /// </summary>
    ISet<object> Hints();
    /// <summary>
    /// Finds all hints of type {@code cls}
    /// </summary>
    Stream<T> Hints<T>(Type cls)
        where T : FileOpenHint
    {
        return Hints().Stream().Filter(cls.IsInstance).Map(cls.Cast<T>);
    }

    /// <summary>
    /// Returns an IOContext with the given hints, if it makes sense to do so for this specific
    /// context. Otherwise, returns this context.
    /// 
    /// <p>The returned context has the same {@link #context()}, {@link #mergeInfo()}, and {@link
    /// #flushInfo()} as this context.
    /// 
    /// <p>This instance is immutable and unaffected by this method call.
    /// </summary>
    Lucene.Store.IOContext WithHints(params object[] hints);
}