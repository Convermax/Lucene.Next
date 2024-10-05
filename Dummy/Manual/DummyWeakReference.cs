using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DummyWeakReference<T>:Reference<T>
{
    public DummyWeakReference(object v, object queue)
    {
    }

    public T Get()
    {
        throw new NotImplementedException();
    }
}
