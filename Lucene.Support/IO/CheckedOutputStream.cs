namespace Lucene.Support;

public class CheckedOutputStream : Stream
{
    private Stream @out;
    private CRC32 crc;

    public CheckedOutputStream(Stream @out, CRC32 crc)
    {
        this.@out = @out;
        this.crc = crc;
    }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Flush()
    {
        @out.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        @out.Write(buffer, offset, count);
        crc.Update(buffer, offset, count);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            @out.Dispose();
        base.Dispose(disposing);
    }
}
