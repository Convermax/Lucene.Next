namespace Lucene.Support;

public class EnumSet<T1> : HashSet<T1>
    where T1 : struct, Enum
{
    public EnumSet(IEnumerable<T1> collection) : base(collection.OrderBy(static v => v))
    {
    }

    public static EnumSet<T1> AllOf(Type type)
    {
        return new EnumSet<T1>(Enum.GetValues<T1>());
    }

    public static EnumSet<T1> NoneOf(Type type)
    {
        return new EnumSet<T1>(Enumerable.Empty<T1>());
    }

    public static EnumSet<T1> ComplementOf(EnumSet<T1> options)
    {
        return new EnumSet<T1>(Enum.GetValues<T1>().Except(options));
    }

    public static EnumSet<T1> Of(params T1[] args)
    {
        return new EnumSet<T1>(args);
    }

    public override bool Equals(object? obj) => obj is not null && Objects.SetEquals(this, obj);

    public override int GetHashCode() => Objects.SetHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
