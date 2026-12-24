using Lucene.Store;

namespace Lucene.Codecs.Compressing;

/// <summary>
/// A data compressor.
/// </summary>
public abstract class Compressor : IDisposable
{
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected Compressor()
    {
    }

    /// <summary>
    /// Compress bytes into <c>out</c>. It is the responsibility of the compressor to add all
    /// necessary information so that a <see cref="Decompressor"/> will know when to stop decompressing bytes
    /// from the stream.
    /// </summary>
    public abstract void Compress(ByteBuffersDataInput buffersInput, DataOutput @out);
    public abstract void Dispose();
}
