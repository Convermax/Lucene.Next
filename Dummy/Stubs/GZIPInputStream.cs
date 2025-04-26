
using System.IO.Compression;

namespace System;
public class GZIPInputStream: GZipStream
{

    public GZIPInputStream(Stream @is): base(@is, CompressionMode.Decompress)
    {
    }
}