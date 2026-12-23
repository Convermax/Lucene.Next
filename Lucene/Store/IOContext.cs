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
    /// A default context for reads that are all performed in the same thread as the one that opens the
    /// underlying storage, which lets the directory confine the input to that thread. It carries no
    /// {@link DataAccessHint}, so callers can set the access pattern with {@link #overrideHints}.
    /// </summary>
    public static readonly Lucene.Store.IOContext READONCE_SINGLETHREAD = new DefaultIOContext(ReadOnceHint.INSTANCE);

    /// <summary>
    /// Returns an {@link IOContext} for merging with the specified {@link MergeInfo}
    /// </summary>
    static Lucene.Store.IOContext Merge(MergeInfo mergeInfo)
    {
        Objects.RequireNonNull(mergeInfo);
        return Merge(mergeInfo, Collections.EmptySet<object>());
    }

    /// <summary>
    /// Returns an {@link IOContext} for merging when the caller does not know how large the merge is.
    /// Unlike {@link #merge(MergeInfo)}, {@link #mergeInfo()} on the returned context is {@code null}.
    /// </summary>
    static IOContext Merge()
    {
        return Merge(null, Collections.EmptySet<object>());
    }

    private static IOContext Merge(MergeInfo mergeInfo, ISet<object> hints)
    {
        ISet<object> copy = DefaultIOContext.CheckOneHintPerType(hints);
        return new AnonymousLuceneStoreIOContext(mergeInfo, copy);
    }

    class AnonymousLuceneStoreIOContext : IOContext
    {
        private MergeInfo mergeInfo;
        private ISet<object> copy;

        public AnonymousLuceneStoreIOContext(MergeInfo mergeInfo, ISet<object> copy)
        {
            this.mergeInfo = mergeInfo;
            this.copy = copy;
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
            return copy;
        }

        public IOContext WithHints(params object[] hints)
        {
            return Merge(mergeInfo, Set.Of(hints));
        }

    }

    /// <summary>
    /// Returns an {@link IOContext} for flushing with the specified {@link FlushInfo}
    /// </summary>
    static Lucene.Store.IOContext Flush(FlushInfo flushInfo)
    {
        return Flush(flushInfo, Collections.EmptySet<object>());
    }

    private static IOContext Flush(FlushInfo flushInfo, ISet<object> hints)
    {
        Objects.RequireNonNull(flushInfo);
        ISet<object> copy = DefaultIOContext.CheckOneHintPerType(hints);
        return new AnonymousLuceneStoreIOContext1(flushInfo, copy);
    }

    class AnonymousLuceneStoreIOContext1 : IOContext
    {
        private FlushInfo flushInfo;
        private ISet<object> copy;

        public AnonymousLuceneStoreIOContext1(FlushInfo flushInfo, ISet<object> copy)
        {
            this.flushInfo = flushInfo;
            this.copy = copy;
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
            return copy;
        }

        public IOContext WithHints(params object[] hints)
        {
            return Flush(flushInfo, Set.Of(hints));
        }

    }

    /// <summary>
    /// The {@link Context} this context is for
    /// </summary>
    Context DoContext();
    /// <summary>
    /// Merge info, or {@code null} if {@link #context()} is not {@link Context#MERGE}, or if it is but
    /// the caller does not know how large the merge is (see {@link #merge()}).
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
    {
        return Hints().Stream().Filter(cls.IsInstance).Map(cls.Cast<T>);
    }

    /// <summary>
    /// Returns all the hints that are not of type {@code cls}
    /// </summary>
    Stream<object> RemoveHints(Type cls)
    {
        return Hints().Stream().Filter(h => !cls.IsInstance(h));
    }

    /// <summary>
    /// Returns an IOContext with the given hints.
    /// 
    /// <p>The returned context has the same {@link #context()}, {@link #mergeInfo()}, and {@link
    /// #flushInfo()} as this context.
    /// 
    /// <p>This instance is immutable and unaffected by this method call.
    /// </summary>
    Lucene.Store.IOContext WithHints(params object[] hints);

    /// <summary>
    /// Returns an IOContext with the given hints added to the ones it already has. A hint it already
    /// has is added once.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if that would give it two different hints of the same type</exception>
    IOContext Union(params object[] hints)
    {
        HashSet<object> merged = new HashSet<object>(Hints());
        merged.UnionWith(hints);
        return WithHints(merged.ToArray());
    }

    /// <summary>
    /// Returns an IOContext with the given hints added to the ones it already has. A hint type that is
    /// already present is overridden by a hint of the same type passed in here.
    ///
    /// <p>Unlike {@link #union}, a hint of the same type as a given hint is replaced rather than
    /// rejected, and unlike {@link #withHints}, existing hints of other types are preserved.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if two of the given hints are of the same type</exception>
    IOContext OverrideHints(params object[] hints)
    {
        IList<object> merged = new List<object>(Hints());
        foreach (object hint in hints)
        {
            merged.RemoveIf(existing => existing.GetType() == hint.GetType());
        }

        Collections.AddAll(merged, hints);
        return WithHints(merged.ToArray());
    }
}