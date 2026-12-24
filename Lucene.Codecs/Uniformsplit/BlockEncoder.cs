namespace Lucene.Codecs.Uniformsplit;


/// <summary>
/// Encodes all the bytes of one block in a single operation. The encoding is per block.
/// </summary>
/// <param name = "blockBytes">The input block bytes to read.</param>
/// <param name = "length">The number of bytes to read from the input.</param>
/// <returns>The encoded block bytes.</returns>
/// <exception cref = "IOException">If an encoding error occurs.</exception>
public delegate WritableBytes BlockEncoder(Lucene.Store.DataInput blockBytes, long length);
/// <summary>
/// Writable byte buffer.
/// </summary

public interface WritableBytes
{
    /// <summary>
    /// Gets the number of bytes.
    /// </summary>
    long Size();
    /// <summary>
    /// Writes the bytes to the provided {@link DataOutput}.
    /// </summary>
    void WriteTo(Lucene.Store.DataOutput dataOutput);
}
