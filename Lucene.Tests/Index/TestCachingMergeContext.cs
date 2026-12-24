using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestCachingMergeContext : LuceneTestCase
{
    public virtual void TestNumDeletesToMerge()
    {
        MockMergeContext mergeContext = new MockMergeContext();
        CachingMergeContext cachingMergeContext = new CachingMergeContext(mergeContext);
        byte[] id = new byte[StringHelper.ID_LENGTH];
        Lucene.Index.SegmentInfo segmentInfo = new Lucene.Index.SegmentInfo(
            new Lucene.Store.ByteBuffersDirectory(),
            Lucene.Util.Version.LATEST,
            Lucene.Util.Version.LATEST,
            "_0",
            1,
            false,
            false,
            TestUtil.GetDefaultCodec(),
            Collections.EmptyMap<string, string>(),
            id,
            Collections.EmptyMap<string, string>(),
            null);
        SegmentCommitInfo info = new SegmentCommitInfo(segmentInfo, 0, 0, 0, 0, 0, id);
        AssertEquals(cachingMergeContext.NumDeletesToMerge(info), 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.Count, 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.GetOrDefault(info, -1), 1);
        AssertEquals(mergeContext.count, 1);
        // increase the mock count
        mergeContext.NumDeletesToMerge(info);
        AssertEquals(mergeContext.count, 2);
        // assert the cache result still one
        AssertEquals(cachingMergeContext.NumDeletesToMerge(info), 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.Count, 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.GetOrDefault(info, -1), 1);
    }

    private sealed class MockMergeContext : MergePolicy.MergeContext
    {
        internal int count = 0;
        public int NumDeletesToMerge(SegmentCommitInfo info)
        {
            this.count += 1;
            return this.count;
        }

        public int NumDeletedDocs(SegmentCommitInfo info)
        {
            return 0;
        }

        public InfoStream GetInfoStream()
        {
            return null;
        }

        public ISet<SegmentCommitInfo> GetMergingSegments()
        {
            return null;
        }
    }
}
