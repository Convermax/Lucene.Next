
namespace J2N;
public class OptionalInt : OptionalOfStruct<int>
{

    public OptionalInt(int? v) : base(v)
    {
    }

    public static OptionalInt Empty()
    {
        throw new NotImplementedException();
    }

    public static OptionalInt Of(long v)
    {
        throw new NotImplementedException();
    }
}