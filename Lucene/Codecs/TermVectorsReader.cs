using Lucene.Index;

namespace Lucene.Codecs;
public abstract class TermVectorsReader : TermVectors, ICloneable, IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected TermVectorsReader()
    {
    }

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
    /// Create a clone that one caller at a time may use to read term vectors.
    /// </summary>
    public abstract TermVectorsReader Clone();
    public abstract void Dispose();

    /// <summary>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called {@link #getMergeInstance()}.
    /// 
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual TermVectorsReader GetMergeInstance()
    {
        return this;
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}