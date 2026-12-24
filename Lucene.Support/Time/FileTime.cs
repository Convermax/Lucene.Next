using System.Globalization;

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
        return other is not null && creationTimeUtc == other.creationTimeUtc;
    }

    public override bool Equals(object? obj)
    {
        return obj is FileTime other && Equals(other);
    }

    public override int GetHashCode()
    {
        return creationTimeUtc.GetHashCode();
    }

    public override string ToString()
    {
        DateTime utc = creationTimeUtc.Kind == DateTimeKind.Utc ? creationTimeUtc : creationTimeUtc.ToUniversalTime();
        string baseText = utc.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        int nanos = (int)(utc.Ticks % TimeSpan.TicksPerSecond) * 100;
        if (nanos == 0)
            return baseText + "Z";
        return $"{baseText}.{nanos.ToString("D9", CultureInfo.InvariantCulture).TrimEnd('0')}Z";
    }
}
