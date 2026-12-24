using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Tests.Index;

public class TestForceMergePolicy : LuceneTestCase
{
    public virtual void DoTestForceMergePolicy()
    {
        MergePolicy mp = new ForceMergePolicy(null);
        AssertNull(mp.FindMerges(null, (SegmentInfos)(null), null));
    }
}
