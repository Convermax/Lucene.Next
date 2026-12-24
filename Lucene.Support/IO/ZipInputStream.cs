using System.IO.Compression;

namespace Lucene.Support;

public class ZipInputStream : Stream, IDisposable
{
    private readonly ZipArchive? archive; // null when the stream is no zip file, which has no entries in Java
    private int next;
    private Stream? entry;

    public ZipInputStream(Stream @in)
    {
        try
        {
            archive = new ZipArchive(@in, ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            @in.Dispose();
        }
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public void CloseEntry()
    {
        entry?.Dispose();
        entry = null;
    }

    public override void Flush()
    {
    }

    public ZipEntry? GetNextEntry()
    {
        CloseEntry();
        if (archive is null || next == archive.Entries.Count)
            return null;
        ZipArchiveEntry found = archive.Entries[next++];
        entry = found.Open();
        return new ZipEntry(found);
    }

    public int Read(byte[] buffer)
    {
        return Read(buffer, 0, buffer.Length);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return entry?.Read(buffer, offset, count) ?? 0;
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
            archive?.Dispose();
        base.Dispose(disposing);
    }
}
