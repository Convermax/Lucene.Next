using J2N;
using Lucene.Tests.Util;

namespace Lucene.Internal.Vectorization;

public class TestVectorizationProvider : LuceneTestCase
{
    public virtual void TestCallerOfGetter()
    {
        ExpectThrows(typeof(IllegalCallerException), TestVectorizationProvider.IllegalCaller);
    }

    private static void IllegalCaller()
    {
        VectorizationProvider.GetInstance();
    }
}
