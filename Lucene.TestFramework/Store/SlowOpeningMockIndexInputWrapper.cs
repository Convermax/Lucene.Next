using Lucene.Internal.Tests;
using Lucene.Store;

namespace Lucene.Tests.Store;

internal class SlowOpeningMockIndexInputWrapper : MockIndexInputWrapper
{
    static SlowOpeningMockIndexInputWrapper()
    {
        TestSecrets.GetFilterInputIndexAccess()(typeof(SlowOpeningMockIndexInputWrapper));
    }

    public SlowOpeningMockIndexInputWrapper(MockDirectoryWrapper dir, string name, IndexInput @delegate, bool confined) : base(dir, name, @delegate, null, confined)
    {
        try
        {
            Thread.Sleep(50);
        }
        catch (System.Threading.ThreadInterruptedException ie)
        {
            try
            {
                base.Dispose();
            }
            catch (Exception _)
            {
            }

            throw new Lucene.Util.ThreadInterruptedException(ie);
        }
    }
}
