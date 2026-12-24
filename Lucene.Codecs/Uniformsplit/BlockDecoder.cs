using Lucene.Util;

namespace Lucene.Codecs.Uniformsplit;
    /// <summary>
    /// Decodes all the bytes of one block in a single operation. The decoding is per block.
    /// </summary>
    /// <param name = "blockBytes">The input block bytes to read.</param>
    /// <param name = "length">The number of bytes to read from the input.</param>
    /// <returns>The decoded block bytes.</returns>
    /// <exception cref = "IOException">If a decoding error occurs.</exception>
     // TODO: this method could return a new interface ReadableBytes which
    // would provide the size and create PositionableDataInput (get/set position)
    // implemented by ByteArrayDataInput and ByteBuffersDataInput.
    // Big length could be supported (> int.MaxValue).
    public delegate BytesRef BlockDecoder(Lucene.Store.DataInput blockBytes, long length);
