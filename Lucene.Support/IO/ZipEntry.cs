namespace Lucene.Support;

public class ZipEntry
{
    private readonly ICSharpCode.SharpZipLib.Zip.ZipEntry entry;

    internal ZipEntry(ICSharpCode.SharpZipLib.Zip.ZipEntry entry)
    {
        this.entry = entry;
    }

    public bool IsDirectory()
    {
        return entry.IsDirectory;
    }

    public string GetName()
    {
        return entry.Name;
    }

    public override string ToString() => entry.Name;
}
