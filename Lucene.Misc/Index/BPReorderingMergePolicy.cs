using Lucene.Index;
using static Lucene.Misc.Index.AbstractBPReorderer;
using Lucene.Store;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using System.Globalization;

namespace Lucene.Misc.Index;
public sealed class BPReorderingMergePolicy : FilterMergePolicy
{
    /// <summary>
    /// Whether a segment has been reordered.
    /// </summary>
    internal static readonly string REORDERED = "bp.reordered";
    private readonly IndexReorderer reorderer;
    private int minNaturalMergeNumDocs = 1;
    private float minNaturalMergeRatioFromBiggestSegment = 0F;
    /// <summary>
    /// Sole constructor. It takes the merge policy that should be used to compute merges, and will
    /// then reorder doc IDs from all merges above the configured minimum doc count, as well as all
    /// forced merges.
    /// 
    /// <p>If you wish to only run reordering upon forced merges, pass {@link Integer#MAX_VALUE} as a
    /// {@code minNaturalMergeNumDocs}. Otherwise a default value of {@code 2^18 = 262,144} is
    /// suggested. This should help retain merging optimizations on small merges while reordering the
    /// larger segments that are important for good search performance.
    /// </summary>
    /// <param name = "in">the merge policy to use to compute merges</param>
    /// <param name = "reorderer">the {@link BPIndexReorderer} to use to renumber doc IDs</param>
    public BPReorderingMergePolicy(MergePolicy @in, IndexReorderer reorderer) : base(@in)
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

    private Lucene.Index.MergePolicy.MergeSpecification MaybeReorder(Lucene.Index.MergePolicy.MergeSpecification spec, bool forced, SegmentInfos infos)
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

            minNumDocs = Math.Max(this.minNaturalMergeNumDocs, (int)(((double)(minNaturalMergeRatioFromBiggestSegment) * maxMaxDoc)));
        }

        Lucene.Index.MergePolicy.MergeSpecification newSpec = new Lucene.Index.MergePolicy.MergeSpecification();
        foreach (Lucene.Index.MergePolicy.OneMerge oneMerge in spec.merges)
        {
            newSpec.Add(new AnonymousLuceneIndexMergePolicyOneMerge(this, oneMerge, minNumDocs));
        }

        return newSpec;
    }

    private sealed class AnonymousLuceneIndexMergePolicyOneMerge : Lucene.Index.MergePolicy.FilterOneMerge
    {
        private readonly SetOnce<bool> reordered = new SetOnce<bool>();

        public AnonymousLuceneIndexMergePolicyOneMerge(BPReorderingMergePolicy pclass, OneMerge oneMerge, int minNumDocs) : base(oneMerge)
        {
            this.pclass = pclass;
            this.oneMerge = oneMerge;
            this.minNumDocs = minNumDocs;
        }

        public override Lucene.Index.Sorter.DocMap Reorder(CodecReader reader, Lucene.Store.Directory dir, Executor executor)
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
                catch (NotEnoughRAMException _)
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

            info.info.AddDiagnostics(Collections.SingletonMap(REORDERED, Convert.ToString(reordered, CultureInfo.InvariantCulture)));
            base.SetMergeInfo(info);
        }
        private readonly BPReorderingMergePolicy pclass;
        private readonly OneMerge oneMerge;
        private readonly int minNumDocs;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return MaybeReorder(base.FindMerges(mergeTrigger, segmentInfos, mergeContext), false, segmentInfos);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        return MaybeReorder(base.FindForcedMerges(segmentInfos, maxSegmentCount, segmentsToMerge, mergeContext), true, segmentInfos);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return MaybeReorder(base.FindForcedDeletesMerges(segmentInfos, mergeContext), true, segmentInfos);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindFullFlushMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        return MaybeReorder(base.FindFullFlushMerges(mergeTrigger, segmentInfos, mergeContext), false, segmentInfos);
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(params CodecReader[] readers)
    {
        // addIndexes is considered a forced merge
        return MaybeReorder(base.FindMerges(readers), true, null);
    }
}