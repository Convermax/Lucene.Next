namespace Lucene.Support;

public class FileTime : IEquatable<FileTime>
{
    private DateTime creationTimeUtc;

    public FileTime(DateTime creationTimeUtc)
    {
        this.creationTimeUtc = creationTimeUtc;
    }

    public bool Equals(FileTime? other)
    {
        return creationTimeUtc == other.creationTimeUtc;
    }
}
