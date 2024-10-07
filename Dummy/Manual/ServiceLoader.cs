using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class ServiceLoader
{
    public static IEnumerable<T> Load<T>(Type clazz, ClassLoader classloader)
    {
        throw new NotImplementedException();
    }

    public class Provider
    {
        public static Type Type(ServiceLoader.Provider provider)
        {
            throw new NotImplementedException();
        }
    }
}
