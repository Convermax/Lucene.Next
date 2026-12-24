namespace Lucene.Support;

public class EnumMap<T1, T2> : Dictionary<T1, T2>
{
    private Type type;

    public EnumMap(Type type)
    {
        this.type = type;
    }

    public EnumMap(Dictionary<T1, T2> dictionary) : base(dictionary)
    {
    }

    public new T2 this[T1 index]
    {
        get
        {
            return TryGetValue(index, out var value) ? value : default!;
        }
        set
        {
            base[index] = value;
        }
    }

    public override bool Equals(object? obj) => obj is not null && Objects.MapEquals(this, obj);

    public override int GetHashCode() => Objects.MapHashCode(this);

    public override string ToString() => JavaText.FormatCollection(this);
}
