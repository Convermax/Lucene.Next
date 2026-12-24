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
        return dateTime.Equals(other.dateTime);
    }
}
