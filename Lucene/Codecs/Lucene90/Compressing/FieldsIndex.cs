using Lucene.Index;

namespace Lucene.Codecs.Lucene90.Compressing;

internal abstract class FieldsIndex : ICloneable, IDisposable
{
    /// <summary>
    /// Get the ID of the block that contains the given docID.
    /// </summary>
    internal abstract long GetBlockID(int docID);
    /// <summary>
    /// Get the start pointer of the block with the given ID.
    /// </summary>
    internal abstract long GetBlockStartPointer(long blockID);
    /// <summary>
    /// Get the number of bytes of the block with the given ID.
    /// </summary>
    internal abstract long GetBlockLength(long blockID);
    /// <summary>
    /// Get the start pointer of the block that contains the given docID.
    /// </summary>
    internal long GetStartPointer(int docID)
    {
        return GetBlockStartPointer(GetBlockID(docID));
    }

    /// <summary>
    /// Check the integrity of the index, with periodic merge abort checks.
    /// </summary>
    internal abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    public abstract FieldsIndex Clone();
    public abstract void Dispose();
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}
