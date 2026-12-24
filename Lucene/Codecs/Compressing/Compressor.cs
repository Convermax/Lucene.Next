using Lucene.Store;

namespace Lucene.Codecs.Compressing;

public abstract class Compressor : IDisposable
{
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected Compressor()
    {
    }

    /// <summary>
    /// Compress bytes into <code>out</code>. It is the responsibility of the compressor to add all
    /// necessary information so that a {@link Decompressor} will know when to stop decompressing bytes
    /// from the stream.
    /// </summary>
    public abstract void Compress(ByteBuffersDataInput buffersInput, Lucene.Store.DataOutput @out);
    public abstract void Dispose();
}
