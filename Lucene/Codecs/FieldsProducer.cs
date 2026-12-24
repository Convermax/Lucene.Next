using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// Abstract API that produces terms, doc, freq, prox, offset and payloads postings.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FieldsProducer : Fields, IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected FieldsProducer()
    {
    }

    public abstract void Dispose();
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
    /// <para>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called <see cref="GetMergeInstance()"/>.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public virtual FieldsProducer GetMergeInstance()
    {
        return this;
    }
}
