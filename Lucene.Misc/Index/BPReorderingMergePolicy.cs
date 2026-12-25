using Lucene.Index;
using Lucene.Util;
using static Lucene.Misc.Index.AbstractBPReorderer;

namespace Lucene.Misc.Index;

/// <summary>
/// A merge policy that reorders merged segments according to a <see cref="BPIndexReorderer"/>. When
/// reordering doesn't have enough RAM, it simply skips reordering in order not to fail the merge. So
/// make sure to give enough RAM to your <see cref="BPIndexReorderer"/> via <c>BPIndexReorderer.SetRAMBudgetMB(double)</c>.
/// </summary>
public sealed class BPReorderingMergePolicy : FilterMergePolicy
{
    /// <summary>
    /// Whether a segment has been reordered.
    /// </summary>
    internal static readonly string REORDERED = "bp.reordered";
    private readonly IIndexReorderer reorderer;
    private int minNaturalMergeNumDocs = 1;
    private float minNaturalMergeRatioFromBiggestSegment = 0F;
    /// <summary>
    /// <para>
    /// Sole constructor. It takes the merge policy that should be used to compute merges, and will
    /// then reorder doc IDs from all merges above the configured minimum doc count, as well as all
    /// forced merges.
    /// </para>
    /// <para>
    /// If you wish to only run reordering upon forced merges, pass <c>int.MAX_VALUE</c> as a
    /// <c>minNaturalMergeNumDocs</c>. Otherwise a default value of <c>2^18 = 262,144</c> is
    /// suggested. This should help retain merging optimizations on small merges while reordering the
    /// larger segments that are important for good search performance.
    /// </para>
    /// </summary>
    /// <param name="in">the merge policy to use to compute merges</param>
    /// <param name="reorderer">the <see cref="BPIndexReorderer"/> to use to renumber doc IDs</param>
    public BPReorderingMergePolicy(MergePolicy @in, IIndexReorderer reorderer) : base(@in)
    {
        this.reorderer = reorderer;
    }

    /// <summary>
    /// Set the minimum number of docs that a merge must have for the resulting segment to be
    /// reordered.
    /// </summary>
    public void SetMinNaturalMergeNumDocs(int minNaturalMergeNumDocs)
    {
        if (minNaturalMergeNumDocs < 1)
        {
            throw new ArgumentException("minNaturalMergeNumDocs must be at least 1, got " + minNaturalMergeNumDocs);
        }

        this.minNaturalMergeNumDocs = minNaturalMergeNumDocs;
    }

    /// <summary>
    /// Set the minimum number of docs that a merge must have for the resulting segment to be
    /// reordered, as a ratio of the total number of documents of the current biggest segment in the
    /// index. This parameter helps only enable reordering on segments that are large enough that they
    /// will significantly contribute to overall search performance.
    /// </summary>
    public void SetMinNaturalMergeRatioFromBiggestSegment(float minNaturalMergeRatioFromBiggestSegment)
    {
        if (minNaturalMergeRatioFromBiggestSegment >= 0 == false || minNaturalMergeRatioFromBiggestSegment < 1 == false)
        {
            throw new ArgumentException("minNaturalMergeRatioFromBiggestSegment must be in [0, 1), got " + minNaturalMergeRatioFromBiggestSegment);
        }

        this.minNaturalMergeRatioFromBiggestSegment = minNaturalMergeRatioFromBiggestSegment;
    }

    private MergePolicy.MergeSpecification MaybeReorder(MergePolicy.MergeSpecification spec, bool forced, SegmentInfos infos)
    {
        if (spec == null)
        {
            return null;
        }

        int minNumDocs;
        if (forced)
        {
            // No minimum size for forced merges
            minNumDocs = 1;
        }
        else
        {
            int maxMaxDoc = 0;
            if (infos != null)
            {
                foreach (SegmentCommitInfo sci in infos)
                {
                    maxMaxDoc = Math.Max(sci.info.MaxDoc(), maxMaxDoc);
                }
            }

            minNumDocs = Math.Max(this.minNaturalMergeNumDocs, (int)((double)minNaturalMergeRatioFromBiggestSegment * maxMaxDoc));
        }

        MergePolicy.MergeSpecification newSpec = new MergePolicy.MergeSpecification();
        foreach (MergePolicy.OneMerge oneMerge in spec.merges)
        {
            newSpec.Add(new AnonymousFilterOneMerge(this, oneMerge, minNumDocs));
        }

        return newSpec;
    }

    private sealed class AnonymousFilterOneMerge : MergePolicy.FilterOneMerge
    {
        private readonly SetOnce<bool> reordered = new SetOnce<bool>();

        public AnonymousFilterOneMerge(BPReorderingMergePolicy pclass, OneMerge oneMerge, int minNumDocs) : base(oneMerge)
        {
            this.pclass = pclass;
            this.minNumDocs = minNumDocs;
        }

        public override Lucene.Index.Sorter.DocMap Reorder(CodecReader reader, Directory dir, Executor executor)
        {
            Lucene.Index.Sorter.DocMap docMap = null;
            // A partitioned merge decides which documents each of its outputs holds, which a
            // reordering of them all would undo. Leave the order alone, as when there is not
            // enough RAM.
            if (IsPartitioned() == false && reader.NumDocs() >= minNumDocs)
            {
                try
                {
                    docMap = this.pclass.reorderer.ComputeDocMap(reader, dir, executor);
                }
                catch (NotEnoughRAMException)
                {
                }
            }

            reordered.Set(docMap != null);
            return docMap;
        }

        public override void SetMergeInfo(SegmentCommitInfo info)
        {
            bool? reordered = this.reordered.TryGet(out bool? dummy);
            if (reordered == null)
            {
                // reordering was not called, likely because an index sort is configured
                reordered = false;
            }

            info.info.AddDiagnostics(Collections.SingletonMap(REORDERED, JavaText.Format(reordered.Value)));
            base.SetMergeInfo(info);
        }

        private readonly BPReorderingMergePolicy pclass;
        private readonly int minNumDocs;
    }

    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return MaybeReorder(base.FindMerges(mergeTrigger, segmentInfos, mergeContext), false, segmentInfos);
    }

    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        return MaybeReorder(base.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext), true, segmentInfos);
    }

    public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return MaybeReorder(base.FindForcedDeletesMerges(segmentInfos, mergeContext), true, segmentInfos);
    }

    public override MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        return MaybeReorder(base.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext), false, segmentInfos);
    }

    public override MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        // addIndexes is considered a forced merge
        return MaybeReorder(base.FindMerges(readers), true, null);
    }
}
