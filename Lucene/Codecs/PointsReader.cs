using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Abstract API to visit point values.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class PointsReader : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PointsReader()
    {
    }

    /// <summary>
    /// <para>
    /// Checks consistency of this reader.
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
    /// Return <see cref="PointValues"/> for the given <c>field</c>. The behavior is undefined if the given
    /// field doesn't have points enabled on its <see cref="FieldInfo"/>.
    /// </summary>
    public abstract PointValues GetValues(string field);
    /// <summary>
    /// <para>
    /// Returns an instance optimized for merging. This instance may only be used in the thread that
    /// acquires it.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public virtual PointsReader GetMergeInstance()
    {
        return this;
    }

    public abstract void Dispose();
}
