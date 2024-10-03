
namespace System;
public class CheckedOutputStream:MemoryStream
{
    private Stream @out;
    private CRC32 crc;

    public CheckedOutputStream(Stream @out, CRC32 crc)
    {
        this.@out = @out;
        this.crc = crc;
    }
}