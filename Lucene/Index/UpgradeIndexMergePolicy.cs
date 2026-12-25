namespace Lucene.Index;

/// <summary>
/// <para>
/// This <see cref="MergePolicy"/> is used for upgrading all existing segments of an index when calling
/// <see cref="IndexWriter.ForceMerge(int)"/>. All other methods delegate to the base <c>MergePolicy</c>
/// given to the constructor. This allows for an as-cheap-as possible upgrade of an older index by
/// only upgrading segments that are created by previous Lucene versions. forceMerge does no longer
/// really merge; it is just used to &quot;forceMerge&quot; older segment versions away.
/// </para>
/// <para>
/// In general one would use <see cref="IndexUpgrader"/>, but for a fully customizable upgrade, you can
/// use this like any other <c>MergePolicy</c> and call <see cref="IndexWriter.ForceMerge(int)"/>:
/// </para>
/// <code>
///  IndexWriterConfig iwc = new IndexWriterConfig(Version.LUCENE_XX, new KeywordAnalyzer());
///  iwc.setMergePolicy(new UpgradeIndexMergePolicy(iwc.getMergePolicy()));
///  IndexWriter w = new IndexWriter(dir, iwc);
///  w.forceMerge(1);
///  w.close();
/// </code>
/// <para>
/// <b>Warning:</b> This merge policy may reorder documents if the index was partially upgraded
/// before calling forceMerge (e.g., documents were added). If your application relies on
/// &quot;monotonicity&quot; of doc IDs (which means that the order in which the documents were added
/// to the index is preserved), do a forceMerge(1) instead. Please note, the delegate <c>MergePolicy</c> may also reorder documents.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="IndexUpgrader"/>
public class UpgradeIndexMergePolicy : FilterMergePolicy
{
    /// <summary>
    /// Wrap the given <see cref="MergePolicy"/> and intercept forceMerge requests to only upgrade segments
    /// written with previous Lucene versions.
    /// </summary>
    public UpgradeIndexMergePolicy(MergePolicy @in) : base(@in)
    {
    }

    /// <summary>
    /// Returns if the given segment should be upgraded. The default implementation will return <c>!Version.LATEST.equals(si.info.getVersion())</c>, so all segments created with a different version
    /// number than this Lucene version will get upgraded.
    /// </summary>
    protected virtual bool ShouldUpgradeSegment(SegmentCommitInfo si)
    {
        return !Version.Latest.Equals(si.info.GetVersion());
    }

    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return @in.FindMerges(null, segmentInfos, mergeContext);
    }

    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        // first find all old segments
        Dictionary<SegmentCommitInfo, bool> oldSegments = new Dictionary<SegmentCommitInfo, bool>();
        foreach (SegmentCommitInfo si in segmentInfos)
        {
            bool? v = segmentsToMerge.GetValueOrDefaultNullable(si);
            if (v != null && ShouldUpgradeSegment(si))
            {
                oldSegments.Put(si, v.Value);
            }
        }

        if (Verbose(mergeContext))
        {
            Message("findForcedMerges: segmentsToUpgrade=" + JavaText.Format(oldSegments), mergeContext);
        }

        if (oldSegments.IsEmpty())
            return null;
        MergePolicy.MergeSpecification spec = @in.FindForcedMerges(segmentInfos, maxSegmentCount, oldSegments, mergeContext);
        if (spec != null)
        {
            // remove all segments that are in merge specification from oldSegments,
            // the resulting set contains all segments that are left over
            // and will be merged to one additional segment:
            foreach (MergePolicy.OneMerge om in spec.merges)
            {
                // om.segments.forEach(::remove) is used here instead of oldSegments.keySet().removeAll()
                // for performance reasons; when om.segments.size() == oldSegments.size()
                // the AbstractSet#removeAll() implementation will iterate the set elements
                // calling list.contains() for each of them, resulting in O(n^2) performance
                om.segments.ForEach(v => oldSegments.Remove(v));
            }
        }

        if (!oldSegments.IsEmpty())
        {
            if (Verbose(mergeContext))
            {
                Message("findForcedMerges: " + @in.GetType().GetSimpleName() + " does not want to merge all old segments, merge remaining ones into new segment: " + JavaText.Format(oldSegments), mergeContext);
            }

            IList<SegmentCommitInfo> newInfos = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo si in segmentInfos)
            {
                if (oldSegments.ContainsKey(si))
                {
                    newInfos.Add(si);
                }
            }

            // add the final merge
            if (spec == null)
            {
                spec = new MergePolicy.MergeSpecification();
            }

            spec.Add(new MergePolicy.OneMerge(newInfos));
        }

        return spec;
    }
}
