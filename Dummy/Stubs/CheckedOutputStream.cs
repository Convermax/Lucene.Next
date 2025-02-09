
namespace System;
public class CheckedOutputStream: Stream
{
    private Stream @out;
    private CRC32 crc;

    public CheckedOutputStream(Stream @out, CRC32 crc)
    {
        this.@out = @out;
        this.crc = crc;
    }

    public override bool CanRead => throw new NotImplementedException();

    public override bool CanSeek => throw new NotImplementedException();

    public override bool CanWrite => throw new NotImplementedException();

    public override long Length => throw new NotImplementedException();

    public override long Position { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

    public override void Flush()
    {
        @out.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotImplementedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotImplementedException();
    }

    public override void SetLength(long value)
    {
        throw new NotImplementedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        crc.Update(buffer, offset, count);
        @out.Write(buffer, offset, count);
    }

    protected override void Dispose(bool disposing)
    {
        @out.Dispose();
        base.Dispose(disposing);
    }
}