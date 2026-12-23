using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class Class
{
    public static Type ForName(string v1)
    {
        return ForName(v1, false, typeof(Class).GetClassLoader());
    }

    public static Type ForName(string v1, bool v2, ClassLoader classLoader)
    {
        var type = classLoader.Load(v1, v2);
        if (type is null)
            throw new ClassNotFoundException(v1);
        if (v2)
        {
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
        }
        return type;
    }

    public static Type ForName(Module module, string cname)
    {
        throw new NotImplementedException();
    }
}
