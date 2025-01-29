using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public static class ObjectUtils
{
    public static void Wait(this Object obj, long time)
    {
        throw new NotImplementedException();
    }
    public static void Wait(this Object obj)
    {
        Monitor.Wait(obj);
    }
    public static void NotifyAll(this Object obj)
    {
        Monitor.PulseAll(obj);
    }
}
