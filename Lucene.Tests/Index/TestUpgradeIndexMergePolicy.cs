using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestUpgradeIndexMergePolicy : BaseMergePolicyTestCase
{
    protected override MergePolicy MergePolicy()
    {
        TieredMergePolicy @in = NewTieredMergePolicy();
        // Avoid low values of the max merged segment size which prevent this merge policy from
        // scaling well
        @in.SetMaxMergedSegmentMB(TestUtil.NextInt(Random(), 1024, 10 * 1024));
        return new UpgradeIndexMergePolicy(@in);
    }

    protected override void AssertSegmentInfos(MergePolicy policy, SegmentInfos infos)
    {
    }

    protected override void AssertMerge(MergePolicy policy, Lucene.Index.MergePolicy.MergeSpecification merge)
    {
    }
}
