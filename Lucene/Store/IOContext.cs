namespace Lucene.Store;

/// <summary>
/// <para>
/// IOContext holds additional details on the merge/search context. An IOContext object can never be
/// passed as a <c>null</c> parameter to either <c>Lucene.Store.Directory.OpenInput(string, IOContext)</c> or <c>Lucene.Store.Directory.CreateOutput(string, IOContext)</c>
/// </para>
/// <para>
/// Implementations of IOContext are immutable and thread-safe.
/// </para>
/// </summary>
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
    /// <para>
    /// A default context for normal reads/writes. Use <c>WithHints</c> to specify additional
    /// information on how the file is to be used.
    /// </para>
    /// <para>
    /// It will use <see cref="ReadAdvice.RANDOM"/> by default, unless set by system property <c>lucene.store.defaultReadAdvice</c>.
    /// </para>
    /// </summary>
    public static readonly IOContext DEFAULT = new DefaultIOContext();
    /// <summary>
    /// <para>
    /// A default context for reads with <see cref="ReadAdvice.SEQUENTIAL"/>.
    /// </para>
    /// <para>
    /// This context should only be used when the read operations will be performed in the same
    /// thread as the thread that opens the underlying storage.
    /// </para>
    /// </summary>
    public static readonly IOContext READONCE = new DefaultIOContext(DataAccessHint.SEQUENTIAL, ReadOnceHint.INSTANCE);

    /// <summary>
    /// A default context for reads that are all performed in the same thread as the one that opens the
    /// underlying storage, which lets the directory confine the input to that thread. It carries no
    /// <see cref="DataAccessHint"/>, so callers can set the access pattern with <c>OverrideHints</c>.
    /// </summary>
    public static readonly IOContext READONCE_SINGLETHREAD = new DefaultIOContext(ReadOnceHint.INSTANCE);

    /// <summary>
    /// Returns an <see cref="IOContext"/> for merging with the specified <see cref="MergeInfo"/>
    /// </summary>
    static IOContext Merge(MergeInfo mergeInfo)
    {
        Objects.RequireNonNull(mergeInfo);
        return Merge(mergeInfo, Collections.EmptySet<object>());
    }

    /// <summary>
    /// Returns an <see cref="IOContext"/> for merging when the caller does not know how large the merge is.
    /// Unlike <see cref="Merge(MergeInfo)"/>, <c>MergeInfo()</c> on the returned context is <c>null</c>.
    /// </summary>
    static IOContext Merge()
    {
        return Merge(null, Collections.EmptySet<object>());
    }

    private static IOContext Merge(MergeInfo mergeInfo, ISet<object> hints)
    {
        ISet<object> copy = DefaultIOContext.CheckOneHintPerType(hints);
        return new AnonymousIOContext(mergeInfo, copy);
    }

    class AnonymousIOContext : IOContext
    {
        private MergeInfo mergeInfo;
        private ISet<object> copy;

        public AnonymousIOContext(MergeInfo mergeInfo, ISet<object> copy)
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
    /// Returns an <see cref="IOContext"/> for flushing with the specified <see cref="FlushInfo"/>
    /// </summary>
    static IOContext Flush(FlushInfo flushInfo)
    {
        return Flush(flushInfo, Collections.EmptySet<object>());
    }

    private static IOContext Flush(FlushInfo flushInfo, ISet<object> hints)
    {
        Objects.RequireNonNull(flushInfo);
        ISet<object> copy = DefaultIOContext.CheckOneHintPerType(hints);
        return new AnonymousIOContext1(flushInfo, copy);
    }

    class AnonymousIOContext1 : IOContext
    {
        private FlushInfo flushInfo;
        private ISet<object> copy;

        public AnonymousIOContext1(FlushInfo flushInfo, ISet<object> copy)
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
    /// The <see cref="Context"/> this context is for
    /// </summary>
    Context DoContext();
    /// <summary>
    /// Merge info, or <c>null</c> if <see cref="Context"/> is not <see cref="Context.MERGE"/>, or if it is but
    /// the caller does not know how large the merge is (see <see cref="Merge()"/>).
    /// </summary>
    MergeInfo MergeInfo();
    /// <summary>
    /// Flush info, if <see cref="Context"/> is <see cref="Context.FLUSH"/>
    /// </summary>
    FlushInfo FlushInfo();
    /// <summary>
    /// Any hints on how the file will be opened
    /// </summary>
    ISet<object> Hints();
    /// <summary>
    /// Finds all hints of type <c>cls</c>
    /// </summary>
    Stream<T> Hints<T>(Type cls)
    {
        return Hints().Stream().Filter(cls.IsInstance).Map(cls.Cast<T>);
    }

    /// <summary>
    /// Returns all the hints that are not of type <c>cls</c>
    /// </summary>
    Stream<object> RemoveHints(Type cls)
    {
        return Hints().Stream().Filter(h => !cls.IsInstance(h));
    }

    /// <summary>
    /// <para>
    /// Returns an IOContext with the given hints.
    /// </para>
    /// <para>
    /// The returned context has the same <see cref="Context"/>, <c>MergeInfo()</c>, and <c>FlushInfo()</c> as this context.
    /// </para>
    /// <para>
    /// This instance is immutable and unaffected by this method call.
    /// </para>
    /// </summary>
    IOContext WithHints(params object[] hints);

    /// <summary>
    /// Returns an IOContext with the given hints added to the ones it already has. A hint it already
    /// has is added once.
    /// </summary>
    /// <exception cref="ArgumentException">if that would give it two different hints of the same type</exception>
    IOContext Union(params object[] hints)
    {
        HashSet<object> merged = new HashSet<object>(Hints());
        merged.UnionWith(hints);
        return WithHints(merged.ToArray());
    }

    /// <summary>
    /// <para>
    /// Returns an IOContext with the given hints added to the ones it already has. A hint type that is
    /// already present is overridden by a hint of the same type passed in here.
    /// </para>
    /// <para>
    /// Unlike <c>Union</c>, a hint of the same type as a given hint is replaced rather than
    /// rejected, and unlike <c>WithHints</c>, existing hints of other types are preserved.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">if two of the given hints are of the same type</exception>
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
