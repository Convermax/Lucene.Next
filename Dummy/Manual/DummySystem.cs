using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class DummySystem
{
    public static StreamWriter err;
    public static StreamWriter @out;

    public static long CurrentTimeMillis()
    {
        throw new NotImplementedException();
    }

    public static void Exit(int exitCode)
    {
        throw new NotImplementedException();
    }

    public static Properties GetProperties()
    {
        throw new NotImplementedException();
    }

    public static string GetProperty(string bULK_MERGE_ENABLED_SYSPROP, string v)
    {
        throw new NotImplementedException();
    }
    public static string GetProperty(string bULK_MERGE_ENABLED_SYSPROP)
    {
        throw new NotImplementedException();
    }

    public static SecurityManager GetSecurityManager()
    {
        throw new NotImplementedException();
    }

    public static bool LineSeparator()
    {
        throw new NotImplementedException();
    }

    public static long NanoTime()
    {
        throw new NotImplementedException();
    }
}
