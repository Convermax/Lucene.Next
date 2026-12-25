using System.IO.Compression;

namespace Lucene.Support;

public class ZipEntry
{
    private readonly ZipArchiveEntry entry;

    internal ZipEntry(ZipArchiveEntry entry)
    {
        this.entry = entry;
    }

    public bool IsDirectory => entry.FullName.EndsWith('/');

    public string Name => entry.FullName;

    public override string ToString() => entry.FullName;
}
