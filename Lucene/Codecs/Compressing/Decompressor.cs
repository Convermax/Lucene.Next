using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.Compressing;

/// <summary>
/// A decompressor.
/// </summary>
public abstract class Decompressor : ICloneable
{
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected Decompressor()
    {
    }

    /// <summary>
    /// Decompress bytes that were stored between offsets <c>offset</c> and <c>offset+length</c> in the original stream from the compressed stream <c>in</c> to <c>bytes</c>
    /// . After returning, the length of <c>bytes</c> (<c>bytes.length</c>) must be equal
    /// to <c>length</c>. Implementations of this method are free to resize <c>bytes</c>
    /// depending on their needs.
    /// </summary>
    /// <param name="in">the input that stores the compressed stream</param>
    /// <param name="originalLength">the length of the original data (before compression)</param>
    /// <param name="offset">bytes before this offset do not need to be decompressed</param>
    /// <param name="length">bytes after <c>offset+length</c> do not need to be decompressed</param>
    /// <param name="bytes">a <see cref="BytesRef"/> where to store the decompressed data</param>
    public abstract void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes);

    /// <summary>
    /// Decompresses bytes, optionally reusing state from a previous successful decompression of the
    /// same compressed block.
    /// </summary>
    public virtual void Decompress(DataInput @in, int originalLength, int offset, int length, BytesRef bytes, bool reuseIfPossible)
    {
        Decompress(@in, originalLength, offset, length, bytes);
    }

    public abstract Decompressor Clone();
    object ICloneable.Clone()
    {
        return Clone();
    }
}
