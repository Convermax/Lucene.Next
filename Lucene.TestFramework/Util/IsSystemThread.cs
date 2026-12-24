using J2N;
using Lucene.Util;

namespace Lucene.Tests.Util;

public class IsSystemThread
{
    internal static readonly bool isJ9;
    static IsSystemThread()
    {
        isJ9 = Constants.JAVA_VENDOR.StartsWith("IBM", StringComparison.Ordinal);
    }

    public virtual bool Test(ThreadWrapper t)
    {
        var threadName = t.GetName();
        switch (threadName)
        {
            case "ClassCache Reaper":
            case "junit-jupiter-timeout-watcher":
            case "JNA Cleaner":
                return true;
        }

        if (isJ9 && t.GetStackTrace().Any(frame => frame.GetClassName().Equals("java.util.Timer$TimerImpl")))
        {
            return true;
        }

        return false;
    }
}
