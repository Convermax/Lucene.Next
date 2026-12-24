using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Abstract API that produces field normalization values
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class NormsProducer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected NormsProducer()
    {
    }

    /// <summary>
    /// Returns <see cref="NumericDocValues"/> for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the given field doesn't
    /// have norms enabled on its <see cref="FieldInfo"/>. The return value is never <c>null</c>.
    /// </summary>
    public abstract NumericDocValues GetNorms(FieldInfo field);
    /// <summary>
    /// <para>
    /// Checks consistency of this producer
    /// </para>
    /// <para>
    /// Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A <c>OneMerge</c> can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </para>
    /// </summary>
    /// <param name="merge">the merge to check for abort, or <c>null</c> for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// <para>
    /// Returns an instance optimized for merging. This instance may only be used from the thread that
    /// acquires it.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public virtual NormsProducer GetMergeInstance()
    {
        return this;
    }

    public abstract void Dispose();
}
