using System.IO.Compression;

namespace J2N;

public class GZIPInputStream : GZipStream
{
    public GZIPInputStream(Stream @is) : base(@is, CompressionMode.Decompress)
    {
    }
}
