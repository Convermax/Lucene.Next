
namespace System;
public class GZIPInputStream:MemoryStream
{
    private Stream @is;

    public GZIPInputStream(Stream @is)
    {
        this.@is = @is;
    }
}