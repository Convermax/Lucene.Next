using System.IO.Compression;

namespace Lucene.Support;

public class ZipEntry
{
    private readonly ZipArchiveEntry entry;

    internal ZipEntry(ZipArchiveEntry entry)
    {
        this.entry = entry;
    }

    public bool IsDirectory()
    {
        return entry.FullName.EndsWith('/');
    }

    public string GetName()
    {
        return entry.FullName;
    }

    public override string ToString() => entry.FullName;
}
