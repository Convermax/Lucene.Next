using J2N;

namespace Lucene.Tests.Util;

public class QuickPatchThreadsFilter : ThreadFilter
{
    private static readonly IsSystemThread @delegate = new IsSystemThread();
    public virtual bool Reject(ThreadWrapper t)
    {
        return @delegate.Test(t);
    }
}
