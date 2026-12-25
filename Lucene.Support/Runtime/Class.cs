using System.Reflection;

namespace Lucene.Support;

public class Class
{
    public static Type ForName(string v1)
    {
        return ForName(v1, false, typeof(Class).Assembly);
    }

    public static Type ForName(string v1, bool v2, Assembly assembly)
    {
        var type = assembly?.GetType(v1);
        if (type is null)
        {
            foreach (var candidate in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = candidate.GetType(v1);
                if (type is not null)
                    break;
            }
        }
        if (type is null)
            throw new ClassNotFoundException(v1);
        if (v2)
        {
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        }
        return type;
    }
}
