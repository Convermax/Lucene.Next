using Lucene.Internal.Tests;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Tests.Store;

internal class SlowClosingMockIndexInputWrapper : MockIndexInputWrapper
{
    static SlowClosingMockIndexInputWrapper()
    {
        TestSecrets.GetFilterInputIndexAccess()(typeof(SlowClosingMockIndexInputWrapper));
    }

    public SlowClosingMockIndexInputWrapper(MockDirectoryWrapper dir, string name, IndexInput @delegate, bool confined) : base(dir, name, @delegate, null, confined)
    {
    }

    [SuppressForbidden(reason: "Thread sleep")]
    public override void Dispose()
    {
        try
        {
            Thread.Sleep(50);
        }
        catch (System.Threading.ThreadInterruptedException ie)
        {
            throw new Lucene.Util.ThreadInterruptedException(ie);
        }
        finally
        {
            base.Dispose();
        }
    }
}
