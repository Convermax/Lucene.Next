namespace Lucene.Support;

public class OptionalInt : OptionalOfStruct<int>
{
    public OptionalInt(int? v) : base(v)
    {
    }
}
