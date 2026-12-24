using Lucene.Index;

namespace Lucene.Codecs;

public abstract class NormsProducer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NormsProducer()
    {
    }

    /// <summary>
    /// Returns {@link NumericDocValues} for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the given field doesn't
    /// have norms enabled on its {@link FieldInfo}. The return value is never {@code null}.
    /// </summary>
    public abstract NumericDocValues GetNorms(FieldInfo field);
    /// <summary>
    /// Checks consistency of this producer
    ///
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A {@code OneMerge} can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </summary>
    /// <param name="merge">the merge to check for abort, or {@code null} for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// Returns an instance optimized for merging. This instance may only be used from the thread that
    /// acquires it.
    ///
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual NormsProducer GetMergeInstance()
    {
        return this;
    }

    public abstract void Dispose();
}
