using Lucene.Index;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Codec API for reading stored fields.
/// </para>
/// <para>
/// You need to implement <c>Document(int, StoredFieldVisitor)</c> to read the stored fields for
/// a document, implement <c>Clone()</c> (creating clones of any IndexInputs used, etc), and <c>Dispose()</c>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class StoredFieldsReader : StoredFields, ICloneable, IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldsReader()
    {
    }

    public abstract StoredFieldsReader Clone();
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
    /// Returns an instance optimized for merging. This instance may not be cloned.
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>
    /// </para>
    /// </summary>
    public virtual StoredFieldsReader GetMergeInstance()
    {
        return this;
    }

    /// <summary>
    /// <para>
    /// Optional: release what <see cref="GetMergeInstance()"/> set up, once the merge is over. Whatever is
    /// not released here is released by <see cref="Dispose()"/>.
    /// </para>
    /// <para>
    /// The default implementation is empty
    /// </para>
    /// </summary>
    public virtual void FinishMerge()
    {
    }

    public abstract void Dispose();
    object ICloneable.Clone()
    {
        return Clone();
    }
}
