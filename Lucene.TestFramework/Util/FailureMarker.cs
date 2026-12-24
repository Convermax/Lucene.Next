using J2N;
using J2N.Threading.Atomic;

namespace Lucene.Tests.Util;

public class FailureMarker : RunListener
{
    internal static readonly AtomicInt32 failures = new AtomicInt32();
    public override void TestFailure(Failure failure)
    {
        failures.IncrementAndGet();
    }

    public static bool HadFailures()
    {
        return failures.Get() > 0;
    }

    internal static int GetFailures()
    {
        return failures.Get();
    }

    public static void ResetFailures()
    {
        failures.Set(0);
    }
}
