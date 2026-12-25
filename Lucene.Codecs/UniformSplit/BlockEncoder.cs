using Lucene.Store;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// Encodes all the bytes of one block in a single operation. The encoding is per block.
/// </summary>
/// <param name = "blockBytes">The input block bytes to read.</param>
/// <param name = "length">The number of bytes to read from the input.</param>
/// <returns>The encoded block bytes.</returns>
/// <exception cref = "IOException">If an encoding error occurs.</exception>
public delegate IWritableBytes BlockEncoder(DataInput blockBytes, long length);
/// <summary>
/// Writable byte buffer.
/// &lt;/summary
/// </summary>

public interface IWritableBytes
{
    /// <summary>
    /// Gets the number of bytes.
    /// </summary>
    long Count { get; }
    /// <summary>
    /// Writes the bytes to the provided <see cref="DataOutput"/>.
    /// </summary>
    void WriteTo(DataOutput dataOutput);
}
