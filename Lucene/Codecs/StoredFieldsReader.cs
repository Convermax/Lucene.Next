using Lucene.Index;

namespace Lucene.Codecs;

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
    /// Checks consistency of this reader.
    ///
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A {@code OneMerge} can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </summary>
    /// <param name="merge">the merge to check for abort, or {@code null} for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// Returns an instance optimized for merging. This instance may not be cloned.
    ///
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual StoredFieldsReader GetMergeInstance()
    {
        return this;
    }

    /// <summary>
    /// Optional: release what {@link #getMergeInstance()} set up, once the merge is over. Whatever is
    /// not released here is released by {@link #close()}.
    ///
    /// <p>The default implementation is empty
    /// </summary>
    public virtual void FinishMerge()
    {
    }

    public abstract void Dispose();
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}
