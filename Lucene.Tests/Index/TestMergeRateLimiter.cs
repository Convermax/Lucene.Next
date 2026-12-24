using Lucene.Documents;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestMergeRateLimiter : LuceneTestCase
{
    public virtual void TestInitDefaults()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Document());
        w.Dispose();
        MergeRateLimiter rateLimiter = new MergeRateLimiter(new MergePolicy.OneMergeProgress());
        AssertEquals(double.PositiveInfinity, rateLimiter.GetMBPerSec(), 0.0);
        AssertTrue(rateLimiter.GetMinPauseCheckBytes() > 0);
        dir.Dispose();
    }
}
