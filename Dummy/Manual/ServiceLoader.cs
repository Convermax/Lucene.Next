using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class ServiceLoader
{
    public static ServiceLoader Load(Type clazz, ClassLoader classloader)
    {
        throw new NotImplementedException();
    }

    public Stream<ServiceLoader.Provider> Stream()
    {
        throw new NotImplementedException();
    }

    public class Provider
    {
        public static Func<ServiceLoader.Provider,Type> Type()
        {
            throw new NotImplementedException();
        }
    }
}
