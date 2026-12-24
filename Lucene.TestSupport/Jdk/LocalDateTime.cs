using System.Globalization;

namespace Lucene.Support;

public class LocalDateTime : IEquatable<LocalDateTime>
{
    private DateTime dateTime;

    public LocalDateTime(DateTime dateTime)
    {
        this.dateTime = dateTime;
    }

    public static LocalDateTime From(DateTime dt)
    {
        return new LocalDateTime(dt);
    }

    public static LocalDateTime Of(int v1, int v2, int v3, int v4, int v5)
    {
        return new LocalDateTime(new DateTime(v1, v2, v3, v4, v5, 0, DateTimeKind.Local));
    }

    public static LocalDateTime Of(int v1, int v2, int v3, int v4, int v5, int v6)
    {
        return new LocalDateTime(new DateTime(v1, v2, v3, v4, v5, v6, DateTimeKind.Local));
    }

    public bool Equals(LocalDateTime? other)
    {
        return other is not null && dateTime.Equals(other.dateTime);
    }

    public override bool Equals(object? obj)
    {
        return obj is LocalDateTime other && Equals(other);
    }

    public override int GetHashCode()
    {
        return dateTime.GetHashCode();
    }

    public override string ToString()
    {
        string baseText = dateTime.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
        int nanos = (int)(dateTime.Ticks % TimeSpan.TicksPerSecond) * 100;
        if (dateTime.Second == 0 && nanos == 0)
            return baseText;
        baseText += ":" + dateTime.Second.ToString("D2", CultureInfo.InvariantCulture);
        if (nanos == 0)
            return baseText;
        if (nanos % 1_000_000 == 0)
            return $"{baseText}.{(nanos / 1_000_000).ToString("D3", CultureInfo.InvariantCulture)}";
        if (nanos % 1_000 == 0)
            return $"{baseText}.{(nanos / 1_000).ToString("D6", CultureInfo.InvariantCulture)}";
        return $"{baseText}.{nanos.ToString("D9", CultureInfo.InvariantCulture)}";
    }
}
