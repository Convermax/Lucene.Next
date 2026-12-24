using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Abstract API that produces numeric, binary, sorted, sortedset, and sortednumeric docvalues.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class DocValuesProducer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected DocValuesProducer()
    {
    }

    /// <summary>
    /// Returns <see cref="NumericDocValues"/> for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the doc values type of
    /// the given field is not <c>DocValuesType.NUMERIC</c>. The return value is never <c>null</c>.
    /// </summary>
    public abstract NumericDocValues GetNumeric(FieldInfo field);
    /// <summary>
    /// Returns <see cref="BinaryDocValues"/> for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the doc values type of
    /// the given field is not <c>DocValuesType.BINARY</c>. The return value is never <c>null</c>.
    /// </summary>
    public abstract BinaryDocValues GetBinary(FieldInfo field);
    /// <summary>
    /// Returns <see cref="SortedDocValues"/> for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the doc values type of
    /// the given field is not <c>DocValuesType.SORTED</c>. The return value is never <c>null</c>.
    /// </summary>
    public abstract SortedDocValues GetSorted(FieldInfo field);
    /// <summary>
    /// Returns <see cref="SortedNumericDocValues"/> for this field. The returned instance need not be
    /// thread-safe: it will only be used by a single thread. The behavior is undefined if the doc
    /// values type of the given field is not <c>DocValuesType.SORTED_NUMERIC</c>. The return value is
    /// never <c>null</c>.
    /// </summary>
    public abstract SortedNumericDocValues GetSortedNumeric(FieldInfo field);
    /// <summary>
    /// Returns <see cref="SortedSetDocValues"/> for this field. The returned instance need not be
    /// thread-safe: it will only be used by a single thread. The behavior is undefined if the doc
    /// values type of the given field is not <c>DocValuesType.SORTED_SET</c>. The return value is
    /// never <c>null</c>.
    /// </summary>
    public abstract SortedSetDocValues GetSortedSet(FieldInfo field);
    /// <summary>
    /// Returns a <see cref="DocValuesSkipper"/> for this field. The returned instance need not be
    /// thread-safe: it will only be used by a single thread. The return value is undefined if <c>FieldInfo.DocValuesSkipIndexType()</c> returns <c>DocValuesSkipIndexType.NONE</c>.
    /// </summary>
    public abstract DocValuesSkipper GetSkipper(FieldInfo field);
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
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called <see cref="GetMergeInstance()"/>.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public virtual DocValuesProducer GetMergeInstance()
    {
        return this;
    }

    public abstract void Dispose();
}
