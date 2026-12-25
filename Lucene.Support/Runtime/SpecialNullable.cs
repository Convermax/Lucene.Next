namespace Lucene.Support;

public class SpecialNullable<T>
    where T : struct
{
    static EqualityComparer<T> comparer = EqualityComparer<T>.Default;
    public readonly T Value = default;

    public static implicit operator T(SpecialNullable<T> v) => v.Value;

    public SpecialNullable(T value)
    {
        this.Value = value;
    }
}
