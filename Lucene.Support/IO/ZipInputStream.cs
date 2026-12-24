namespace Lucene.Support;

public class ZipInputStream : Stream, IDisposable
{
    private readonly ICSharpCode.SharpZipLib.Zip.ZipInputStream inner;

    public ZipInputStream(Stream @in)
    {
        inner = new ICSharpCode.SharpZipLib.Zip.ZipInputStream(@in);
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public void CloseEntry()
    {
        inner.CloseEntry();
    }

    public override void Flush()
    {
    }

    public ZipEntry? GetNextEntry()
    {
        var entry = inner.GetNextEntry();
        return entry is null ? null : new ZipEntry(entry);
    }

    public int Read(byte[] buffer)
    {
        return inner.Read(buffer, 0, buffer.Length);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return inner.Read(buffer, offset, count);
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
        throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            inner.Dispose();
        base.Dispose(disposing);
    }
}
