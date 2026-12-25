using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// a wrapper of IndexWriter MergeContext. Try to cache the <c>NumDeletesToMerge(SegmentCommitInfo)</c> result in merge phase, to avoid duplicate calculation
/// </summary>
internal class CachingMergeContext : MergePolicy.IMergeContext
{
    internal readonly MergePolicy.IMergeContext mergeContext;
    internal readonly Dictionary<SegmentCommitInfo, int> cachedNumDeletesToMerge = new Dictionary<SegmentCommitInfo, int>();
    internal CachingMergeContext(MergePolicy.IMergeContext mergeContext)
    {
        this.mergeContext = mergeContext;
    }

    public int NumDeletesToMerge(SegmentCommitInfo info)
    {
        int? numDeletesToMerge = cachedNumDeletesToMerge.GetValueOrDefaultNullable(info, null);
        if (numDeletesToMerge != null)
        {
            return numDeletesToMerge.Value;
        }

        numDeletesToMerge = mergeContext.NumDeletesToMerge(info);
        cachedNumDeletesToMerge.Put(info, numDeletesToMerge.Value);
        return numDeletesToMerge.Value;
    }

    public int NumDeletedDocs(SegmentCommitInfo info)
    {
        return mergeContext.NumDeletedDocs(info);
    }

    public InfoStream GetInfoStream()
    {
        return mergeContext.GetInfoStream();
    }

    public ISet<SegmentCommitInfo> GetMergingSegments()
    {
        return mergeContext.GetMergingSegments();
    }
}
