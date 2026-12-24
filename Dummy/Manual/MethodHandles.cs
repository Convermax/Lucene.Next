using J2N.IO;
using System.Reflection;

namespace J2N;
public class MethodHandles
{
    public static VarHandle<T> ByteArrayViewVarHandle<T>(ByteOrder order)
        where T : unmanaged
    {
        return new VarHandle<T>(order);
    }

    public static Lookup PublicLookup()
    {
        throw new NotImplementedException();
    }
    public static Lookup GetLookup()
    {
        throw new NotImplementedException();
    }

    public class Lookup
    {
        public Type FindClass(string v)
        {
            throw new NotImplementedException();
        }

        public Type EnsureInitialized(Type targetClass)
        {
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(targetClass.TypeHandle);
            return targetClass;
        }

        public MethodHandle FindConstructor(Type clazz, MethodType nO_ARG_CTOR)
        {
            throw new NotImplementedException();
        }
    }
}