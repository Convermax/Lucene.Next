using System.IO.Compression;

namespace Lucene.Support;

public class GZIPInputStream : GZipStream
{
    public GZIPInputStream(Stream @is) : base(@is, CompressionMode.Decompress)
    {
    }
}
