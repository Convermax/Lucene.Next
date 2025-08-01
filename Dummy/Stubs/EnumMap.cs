
namespace J2N;
public class EnumMap<T1, T2>:Dictionary<T1,T2>
{
    private Type type;

    public EnumMap(Type type)
    {
        this.type = type;
    }

    public EnumMap(Dictionary<T1, T2> dictionary)
    {
    }

    public new T2 this[T1 index]
    {
        get
        {
            throw new NotImplementedException();
        }
    }
}