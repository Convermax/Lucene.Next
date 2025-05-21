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

namespace Org.Apache.Lucene.Index;
public class TieredMergePolicy : MergePolicy
{
    /// <summary>
    /// Default noCFSRatio. If a merge's size is {@code >= 10%} of the index, then we disable compound
    /// file for it.
    /// </summary>
    /// <remarks>@seeMergePolicy#setNoCFSRatio</remarks>
    public static readonly double DEFAULT_NO_CFS_RATIO = 0.1;
    // value and segsPerTier to avoid suboptimal merging.
    private int maxMergeAtOnce = 10;
    private long maxMergedSegmentBytes = 5 * 1024 * 1024 * 1024;
    private long floorSegmentBytes = 2 * 1024 * 1024;
    private double segsPerTier = 10;
    private double forceMergeDeletesPctAllowed = 10;
    private double deletesPctAllowed = 20;
    private int targetSearchConcurrency = 1;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public TieredMergePolicy() : base(DEFAULT_NO_CFS_RATIO, MergePolicy.DEFAULT_MAX_CFS_SEGMENT_SIZE)
    {
    }

    /// <summary>
    /// Maximum number of segments to be merged at a time during "normal" merging. Default is 10.
    /// </summary>
    public virtual TieredMergePolicy SetMaxMergeAtOnce(int v)
    {
        if (v < 2)
        {
            throw new ArgumentException("maxMergeAtOnce must be > 1 (got " + v + ")");
        }

        maxMergeAtOnce = v;
        return this;
    }

    private enum MERGE_TYPE
    {
        NATURAL,
        FORCE_MERGE,
        FORCE_MERGE_DELETES
    }

    /// <summary>
    /// Returns the current maxMergeAtOnce setting.
    /// </summary>
    /// <remarks>@see#setMaxMergeAtOnce</remarks>
    public virtual int GetMaxMergeAtOnce()
    {
        return maxMergeAtOnce;
    }

    /// <summary>
    /// Maximum sized segment to produce during normal merging. This setting is approximate: the
    /// estimate of the merged segment size is made by summing sizes of to-be-merged segments
    /// (compensating for percent deleted docs). Default is 5 GB.
    /// </summary>
    public virtual TieredMergePolicy SetMaxMergedSegmentMB(double v)
    {
        if (v < 0)
        {
            throw new ArgumentException("maxMergedSegmentMB must be >=0 (got " + v + ")");
        }

        v *= 1024 * 1024;
        maxMergedSegmentBytes = v > long.MaxValue ? long.MaxValue : (long)(v);
        return this;
    }

    /// <summary>
    /// Returns the current maxMergedSegmentMB setting.
    /// </summary>
    /// <remarks>@see#setMaxMergedSegmentMB</remarks>
    public virtual double GetMaxMergedSegmentMB()
    {
        return maxMergedSegmentBytes / 1024 / 1024;
    }

    /// <summary>
    /// Controls the maximum percentage of deleted documents that is tolerated in the index. Lower
    /// values make the index more space efficient at the expense of increased CPU and I/O activity.
    /// Values must be between 5 and 50. Default value is 20.
    /// 
    /// <p>When the maximum delete percentage is lowered, the indexing thread will call for merges more
    /// often, meaning that write amplification factor will be increased. Write amplification factor
    /// measures the number of times each document in the index is written. A higher write
    /// amplification factor will lead to higher CPU and I/O activity as indicated above.
    /// </summary>
    public virtual TieredMergePolicy SetDeletesPctAllowed(double v)
    {
        if (v < 5 || v > 50)
        {
            throw new ArgumentException("indexPctDeletedTarget must be >= 5.0 and <= 50 (got " + v + ")");
        }

        deletesPctAllowed = v;
        return this;
    }

    /// <summary>
    /// Returns the current deletesPctAllowed setting.
    /// </summary>
    /// <remarks>@see#setDeletesPctAllowed</remarks>
    public virtual double GetDeletesPctAllowed()
    {
        return deletesPctAllowed;
    }

    /// <summary>
    /// Segments smaller than this size are merged more aggressively:
    /// 
    /// <ul>
    ///   <li>They are candidates for full-flush merges, in order to reduce the number of segments in
    ///       the index prior to opening a new point-in-time view of the index.
    ///   <li>For background merges, smaller segments are "rounded up" to this size.
    /// </ul>
    /// 
    /// In both cases, this helps prevent frequent flushing of tiny segments to create a long tail of
    /// small segments in the index. Default is 2MB.
    /// </summary>
    public virtual TieredMergePolicy SetFloorSegmentMB(double v)
    {
        if (v <= 0)
        {
            throw new ArgumentException("floorSegmentMB must be > 0.0 (got " + v + ")");
        }

        v *= 1024 * 1024;
        floorSegmentBytes = v > long.MaxValue ? long.MaxValue : (long)(v);
        return this;
    }

    /// <summary>
    /// Returns the current floorSegmentMB.
    /// </summary>
    /// <remarks>@see#setFloorSegmentMB</remarks>
    public virtual double GetFloorSegmentMB()
    {
        return floorSegmentBytes / (1024 * 1024);
    }

    protected override long MaxFullFlushMergeSize()
    {
        return floorSegmentBytes;
    }

    /// <summary>
    /// When forceMergeDeletes is called, we only merge away a segment if its delete percentage is over
    /// this threshold. Default is 10%.
    /// </summary>
    public virtual TieredMergePolicy SetForceMergeDeletesPctAllowed(double v)
    {
        if (v < 0 || v > 100)
        {
            throw new ArgumentException("forceMergeDeletesPctAllowed must be between 0.0 and 100.0 inclusive (got " + v + ")");
        }

        forceMergeDeletesPctAllowed = v;
        return this;
    }

    /// <summary>
    /// Returns the current forceMergeDeletesPctAllowed setting.
    /// </summary>
    /// <remarks>@see#setForceMergeDeletesPctAllowed</remarks>
    public virtual double GetForceMergeDeletesPctAllowed()
    {
        return forceMergeDeletesPctAllowed;
    }

    /// <summary>
    /// Sets the allowed number of segments per tier. Smaller values mean more merging but fewer
    /// segments.
    /// 
    /// <p>Default is 10.0.
    /// </summary>
    public virtual TieredMergePolicy SetSegmentsPerTier(double v)
    {
        if (v < 2)
        {
            throw new ArgumentException("segmentsPerTier must be >= 2.0 (got " + v + ")");
        }

        segsPerTier = v;
        return this;
    }

    /// <summary>
    /// Returns the current segmentsPerTier setting.
    /// </summary>
    /// <remarks>@see#setSegmentsPerTier</remarks>
    public virtual double GetSegmentsPerTier()
    {
        return segsPerTier;
    }

    /// <summary>
    /// Sets the target search concurrency. This prevents creating segments that are bigger than
    /// maxDoc/targetSearchConcurrency, which in turn makes the work parallelizable into
    /// targetSearchConcurrency slices of similar doc counts. It also makes merging less aggressive, as
    /// higher values result in indices that do less merging and have more segments
    /// </summary>
    public virtual TieredMergePolicy SetTargetSearchConcurrency(int targetSearchConcurrency)
    {
        if (targetSearchConcurrency < 1)
        {
            throw new ArgumentException("targetSearchConcurrency must be >= 1 (got " + targetSearchConcurrency + ")");
        }

        this.targetSearchConcurrency = targetSearchConcurrency;
        return this;
    }

    /// <summary>
    /// Returns the target search concurrency.
    /// </summary>
    public virtual int GetTargetSearchConcurrency()
    {
        return targetSearchConcurrency;
    }

    private class SegmentSizeAndDocs
    {
        private readonly SegmentCommitInfo segInfo;
        /// Size of the segment in bytes, pro-rated by the number of live documents.
        private readonly long sizeInBytes;
        private readonly int delCount;
        private readonly int maxDoc;
        private readonly string name;
        internal SegmentSizeAndDocs(SegmentCommitInfo info, long sizeInBytes, int segDelCount)
        {
            segInfo = info;
            this.name = info.info.name;
            this.sizeInBytes = sizeInBytes;
            this.delCount = segDelCount;
            this.maxDoc = info.info.MaxDoc();
        }
    }

    /// <summary>
    /// Holds score and explanation for a single candidate merge.
    /// </summary>
    protected abstract class MergeScore
    {
        /// <summary>
        /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
        /// </summary>
        protected MergeScore()
        {
        }

        /// <summary>
        /// Returns the score for this merge candidate; lower scores are better.
        /// </summary>
        internal abstract double GetScore();
        /// <summary>
        /// Human readable explanation of how the merge got this score.
        /// </summary>
        internal abstract string GetExplanation();
    }

    private IList<SegmentSizeAndDocs> GetSortedBySegmentSize(SegmentInfos infos, MergeContext mergeContext)
    {
        IList<SegmentSizeAndDocs> sortedBySize = new List();
        foreach (SegmentCommitInfo info in infos)
        {
            sortedBySize.Add(new SegmentSizeAndDocs(info, Size(info, mergeContext), mergeContext.NumDeletesToMerge(info)));
        }

        sortedBySize.Sort(((o1, o2) =>
        {
            // Sort by largest size:
            int cmp = Long.Compare(o2.sizeInBytes, o1.sizeInBytes);
            if (cmp == 0)
            {
                cmp = o1.name.CompareTo(o2.name);
            }

            return cmp;
        }));
        return sortedBySize;
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos infos, MergeContext mergeContext)
    {
        HashSet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        // Compute total index bytes & print details about the index
        long totIndexBytes = 0;
        long minSegmentBytes = long.MaxValue;
        int totalDelDocs = 0;
        int totalMaxDoc = 0;
        long mergingBytes = 0;
        IList<SegmentSizeAndDocs> sortedInfos = GetSortedBySegmentSize(infos, mergeContext);
        IEnumerator<SegmentSizeAndDocs> iter = sortedInfos.GetEnumerator();
        while (iter.HasNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Next();
            long segBytes = segSizeDocs.sizeInBytes;
            if (Verbose(mergeContext))
            {
                string extra = merging.Contains(segSizeDocs.segInfo) ? " [merging]" : "";
                if (segBytes >= maxMergedSegmentBytes)
                {
                    extra += " [skip: too large]";
                }
                else if (segBytes < floorSegmentBytes)
                {
                    extra += " [floored]";
                }

                Message("  seg=" + SegString(mergeContext, Collections.Singleton(segSizeDocs.segInfo)) + " size=" + String.Format(Locale.ROOT, "%.3f", segBytes / 1024 / 1024) + " MB" + extra, mergeContext);
            }

            if (merging.Contains(segSizeDocs.segInfo))
            {
                mergingBytes += segSizeDocs.sizeInBytes;
                iter.Remove();
                // only count live docs in the total max doc
                totalMaxDoc += segSizeDocs.maxDoc - segSizeDocs.delCount;
            }
            else
            {
                totalDelDocs += segSizeDocs.delCount;
                totalMaxDoc += segSizeDocs.maxDoc;
            }

            minSegmentBytes = Math.Min(segBytes, minSegmentBytes);
            totIndexBytes += segBytes;
        }

        if (!(totalMaxDoc >= 0))
            Debug.Fail("totalMaxDoc>=0");
        if (!(totalDelDocs >= 0))
            Debug.Fail("totalDelDocs>=0");
        double totalDelPct = 100 * (double)(totalDelDocs) / totalMaxDoc;
        int allowedDelCount = (int)((deletesPctAllowed * totalMaxDoc / 100));
        // If we're above certain thresholds of deleted docs, we can merge very large segments.
        int tooBigCount = 0;
        // segments on the highest tier without over-merging on the lower tiers.
        int concurrencyCount = 0;
        iter = sortedInfos.GetEnumerator();
        double allowedSegCount = 0;
        // 2> overall percent deleted docs large and this segment is large and has few deleted docs
        while (iter.HasNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Next();
            double segDelPct = 100 * (double)(segSizeDocs.delCount) / (double)(segSizeDocs.maxDoc);
            if (segSizeDocs.sizeInBytes > maxMergedSegmentBytes / 2 && (totalDelPct <= deletesPctAllowed || segDelPct <= deletesPctAllowed))
            {
                iter.Remove();
                tooBigCount++;
                totIndexBytes -= segSizeDocs.sizeInBytes;
                allowedDelCount -= segSizeDocs.delCount;
            }
            else if (concurrencyCount + tooBigCount < targetSearchConcurrency - 1)
            {
                // avoid over merging on the lower levels.
                concurrencyCount++;
                allowedSegCount++;
                totIndexBytes -= segSizeDocs.sizeInBytes;
            }
        }

        allowedDelCount = Math.Max(0, allowedDelCount);
        int mergeFactor = (int)(Math.Min(maxMergeAtOnce, segsPerTier));
        // Compute max allowed segments for the remainder of the index
        long levelSize = Math.Max(minSegmentBytes, floorSegmentBytes);
        long bytesLeft = totIndexBytes;
        while (true)
        {
            double segCountLevel = bytesLeft / (double)(levelSize);
            if (segCountLevel < segsPerTier || levelSize == maxMergedSegmentBytes)
            {
                allowedSegCount += Math.Ceil(segCountLevel);
                break;
            }

            allowedSegCount += segsPerTier;
            bytesLeft -= segsPerTier * levelSize;
            levelSize = Math.Min(maxMergedSegmentBytes, levelSize * mergeFactor);
        }

        // if segment sizes are below the floor size
        allowedSegCount = Math.Max(allowedSegCount, Math.Max(segsPerTier, targetSearchConcurrency));
        int allowedDocCount = GetMaxAllowedDocs(totalMaxDoc, totalDelDocs);
        if (Verbose(mergeContext) && tooBigCount > 0)
        {
            Message("  allowedSegmentCount=" + allowedSegCount + " vs count=" + infos.Count() + " (eligible count=" + sortedInfos.Count() + ") tooBigCount= " + tooBigCount + "  allowedDocCount=" + allowedDocCount + " vs doc count=" + infos.TotalMaxDoc(), mergeContext);
        }

        return DoFindMerges(sortedInfos, maxMergedSegmentBytes, mergeFactor, (int)(allowedSegCount), allowedDelCount, allowedDocCount, MERGE_TYPE.NATURAL, mergeContext, mergingBytes >= maxMergedSegmentBytes);
    }

    private Org.Apache.Lucene.Index.MergePolicy.MergeSpecification DoFindMerges(IList<SegmentSizeAndDocs> sortedEligibleInfos, long maxMergedSegmentBytes, int mergeFactor, int allowedSegCount, int allowedDelCount, int allowedDocCount, MERGE_TYPE mergeType, MergeContext mergeContext, bool maxMergeIsRunning)
    {
        IList<SegmentSizeAndDocs> sortedEligible = new List(sortedEligibleInfos);
        Dictionary<SegmentCommitInfo, SegmentSizeAndDocs> segInfosSizes = new Dictionary();
        foreach (SegmentSizeAndDocs segSizeDocs in sortedEligible)
        {
            segInfosSizes.Put(segSizeDocs.segInfo, segSizeDocs);
        }

        int originalSortedSize = sortedEligible.Count;
        if (Verbose(mergeContext))
        {
            Message("findMerges: " + originalSortedSize + " segments", mergeContext);
        }

        if (originalSortedSize == 0)
        {
            return null;
        }

        HashSet<SegmentCommitInfo> toBeMerged = new HashSet();
        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = null;
        // merge next time around.
        bool haveOneLargeMerge = false;
        while (true)
        {
            // prior iterations
            IEnumerator<SegmentSizeAndDocs> iter = sortedEligible.GetEnumerator();
            while (iter.HasNext())
            {
                SegmentSizeAndDocs segSizeDocs = iter.Next();
                if (toBeMerged.Contains(segSizeDocs.segInfo))
                {
                    iter.Remove();
                }
            }

            if (Verbose(mergeContext))
            {
                Message("  allowedSegmentCount=" + allowedSegCount + " vs count=" + originalSortedSize + " (eligible count=" + sortedEligible.Count + ")", mergeContext);
            }

            if (sortedEligible.Count == 0)
            {
                return spec;
            }

            int remainingDelCount = sortedEligible.Stream().MapToInt(((c) => c.delCount)).Sum();
            if (mergeType == MERGE_TYPE.NATURAL && sortedEligible.Count <= allowedSegCount && remainingDelCount <= allowedDelCount)
            {
                return spec;
            }

            // OK we are over budget -- find best merge!
            MergeScore bestScore = null;
            IList<SegmentCommitInfo> best = null;
            bool bestTooLarge = false;
            long bestMergeBytes = 0;
            for (int startIdx = 0; startIdx < sortedEligible.Count; startIdx++)
            {
                long totAfterMergeBytes = 0;
                IList<SegmentCommitInfo> candidate = new List();
                bool hitTooLarge = false;
                long bytesThisMerge = 0;
                long docCountThisMerge = 0;
                for (int idx = startIdx; idx < sortedEligible.Count && candidate.Count < mergeFactor && bytesThisMerge < maxMergedSegmentBytes && (bytesThisMerge < floorSegmentBytes || docCountThisMerge <= allowedDocCount); idx++)
                {
                    SegmentSizeAndDocs segSizeDocs = sortedEligible[idx];
                    long segBytes = segSizeDocs.sizeInBytes;
                    int segDocCount = segSizeDocs.maxDoc - segSizeDocs.delCount;
                    if (totAfterMergeBytes + segBytes > maxMergedSegmentBytes || (totAfterMergeBytes > floorSegmentBytes && docCountThisMerge + segDocCount > allowedDocCount))
                    {
                        // time (until they accumulate enough deletes).
                        hitTooLarge |= totAfterMergeBytes + segBytes > maxMergedSegmentBytes;
                        if (candidate.Count == 0)
                        {
                            // singleton merges
                            candidate.Add(segSizeDocs.segInfo);
                            bytesThisMerge += segBytes;
                        }

                        // to try different permutations.
                        continue;
                    }

                    candidate.Add(segSizeDocs.segInfo);
                    bytesThisMerge += segBytes;
                    docCountThisMerge += segDocCount;
                    totAfterMergeBytes += segBytes;
                }

                // segments, and already pre-excluded the too-large segments:
                if (!(candidate.Count > 0))
                    Debug.Fail("candidate.Count>0");
                SegmentSizeAndDocs maxCandidateSegmentSize = segInfosSizes[candidate[0]];
                if (hitTooLarge == false && mergeType == MERGE_TYPE.NATURAL && bytesThisMerge < maxCandidateSegmentSize.sizeInBytes * 1.5 && maxCandidateSegmentSize.delCount < maxCandidateSegmentSize.maxDoc * deletesPctAllowed / 100)
                {
                    // without introducing new segments of a similar size for instance.
                    continue;
                }

                // looping around...
                if (candidate.Count == 1 && maxCandidateSegmentSize.delCount == 0)
                {
                    continue;
                }

                // Stop here.
                if (bestScore != null && hitTooLarge == false && candidate.Count < mergeFactor)
                {
                    break;
                }

                MergeScore score = Score(candidate, hitTooLarge, segInfosSizes);
                if (Verbose(mergeContext))
                {
                    Message("  maybe=" + SegString(mergeContext, candidate) + " score=" + score.GetScore() + " " + score.GetExplanation() + " tooLarge=" + hitTooLarge + " size=" + String.Format(Locale.ROOT, "%.3f MB", totAfterMergeBytes / 1024 / 1024), mergeContext);
                }

                if ((bestScore == null || score.GetScore() < bestScore.GetScore()) && (!hitTooLarge || !maxMergeIsRunning))
                {
                    best = candidate;
                    bestScore = score;
                    bestTooLarge = hitTooLarge;
                    bestMergeBytes = totAfterMergeBytes;
                }
            }

            if (best == null)
            {
                return spec;
            }

            // we should remove this.
            if (haveOneLargeMerge == false || bestTooLarge == false || mergeType == MERGE_TYPE.FORCE_MERGE_DELETES)
            {
                haveOneLargeMerge |= bestTooLarge;
                if (spec == null)
                {
                    spec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
                }

                Org.Apache.Lucene.Index.MergePolicy.OneMerge merge = new Org.Apache.Lucene.Index.MergePolicy.OneMerge(best);
                spec.Add(merge);
                if (Verbose(mergeContext))
                {
                    Message("  add merge=" + SegString(mergeContext, merge.segments) + " size=" + String.Format(Locale.ROOT, "%.3f MB", bestMergeBytes / 1024 / 1024) + " score=" + String.Format(Locale.ROOT, "%.3f", bestScore.GetScore()) + " " + bestScore.GetExplanation() + (bestTooLarge ? " [max merge]" : ""), mergeContext);
                }
            }

            // consideration on the next loop.
            toBeMerged.AddAll(best);
        }
    }

    /// <summary>
    /// Expert: scores one merge; subclasses can override.
    /// </summary>
    protected virtual MergeScore Score(IList<SegmentCommitInfo> candidate, bool hitTooLarge, Dictionary<SegmentCommitInfo, SegmentSizeAndDocs> segmentsSizes)
    {
        long totBeforeMergeBytes = 0;
        long totAfterMergeBytes = 0;
        long totAfterMergeBytesFloored = 0;
        foreach (SegmentCommitInfo info in candidate)
        {
            long segBytes = segmentsSizes[info].sizeInBytes;
            totAfterMergeBytes += segBytes;
            totAfterMergeBytesFloored += FloorSize(segBytes);
            totBeforeMergeBytes += info.SizeInBytes();
        }

        // O(N^2) merge cost over time:
        double skew;
        if (hitTooLarge)
        {
            // over time:
            int mergeFactor = (int)(Math.Min(maxMergeAtOnce, segsPerTier));
            skew = 1 / mergeFactor;
        }
        else
        {
            skew = ((double)(FloorSize(segmentsSizes[candidate[0]].sizeInBytes))) / totAfterMergeBytesFloored;
        }

        // mergeScore is better):
        double mergeScore = skew;
        // order to avoid the large merges:
        mergeScore *= Math.Pow((double)(totAfterMergeBytes), 0.05);
        // Strongly favor merges that reclaim deletes:
        double nonDelRatio = ((double)(totAfterMergeBytes)) / totBeforeMergeBytes;
        mergeScore *= Math.Pow(nonDelRatio, 2);
        double finalMergeScore = mergeScore;
        return new AnonymousMergeScore(finalMergeScore, skew, nonDelRatio);
    }

    private sealed class AnonymousMergeScore : MergeScore
    {
        public override double GetScore()
        {
            return finalMergeScore;
        }

        public override string GetExplanation()
        {
            return "skew=" + String.Format(Locale.ROOT, "%.3f", skew) + " nonDelRatio=" + String.Format(Locale.ROOT, "%.3f", nonDelRatio);
        }

        private readonly double finalMergeScore;
        private readonly // O(N^2) merge cost over time:
        double skew;
        private readonly // Strongly favor merges that reclaim deletes:
        double nonDelRatio;
        public AnonymousMergeScore(double finalMergeScore, // O(N^2) merge cost over time:
        double skew, // Strongly favor merges that reclaim deletes:
        double nonDelRatio)
        {
            this.finalMergeScore = finalMergeScore;
            this.skew = skew;
            this.nonDelRatio = nonDelRatio;
        }
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos infos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        if (Verbose(mergeContext))
        {
            Message("findForcedMerges maxSegmentCount=" + maxSegmentCount + " infos=" + SegString(mergeContext, infos) + " segmentsToMerge=" + segmentsToMerge, mergeContext);
        }

        IList<SegmentSizeAndDocs> sortedSizeAndDocs = GetSortedBySegmentSize(infos, mergeContext);
        long totalMergeBytes = 0;
        HashSet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        // shouldn't add it in again.
        IEnumerator<SegmentSizeAndDocs> iter = sortedSizeAndDocs.GetEnumerator();
        bool forceMergeRunning = false;
        while (iter.HasNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Next();
            bool isOriginal = segmentsToMerge[segSizeDocs.segInfo];
            if (isOriginal == null)
            {
                iter.Remove();
            }
            else
            {
                if (merging.Contains(segSizeDocs.segInfo))
                {
                    forceMergeRunning = true;
                    iter.Remove();
                }
                else
                {
                    totalMergeBytes += segSizeDocs.sizeInBytes;
                }
            }
        }

        long maxMergeBytes = maxMergedSegmentBytes;
        // Set the maximum segment size based on how many segments have been specified.
        if (maxSegmentCount == 1)
        {
            maxMergeBytes = long.MaxValue;
        }
        else if (maxSegmentCount != int.MaxValue)
        {
            maxMergeBytes = Math.Max((long)((((double)(totalMergeBytes) / (double)(maxSegmentCount)))), maxMergedSegmentBytes);
            // we want and have to re-merge in the code at the bottom of this method.
            maxMergeBytes = (long)(((double)(maxMergeBytes) * 1.25));
        }

        iter = sortedSizeAndDocs.GetEnumerator();
        bool foundDeletes = false;
        while (iter.HasNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Next();
            bool isOriginal = segmentsToMerge[segSizeDocs.segInfo];
            if (segSizeDocs.delCount != 0)
            {
                // This is forceMerge; all segments with deleted docs should be merged.
                if (isOriginal != null && isOriginal)
                {
                    foundDeletes = true;
                }

                continue;
            }

            // Let the scoring handle whether to merge large segments.
            if (maxSegmentCount == int.MaxValue && isOriginal != null && isOriginal == false)
            {
                iter.Remove();
            }

            // Don't try to merge a segment with no deleted docs that's over the max size.
            if (maxSegmentCount != int.MaxValue && segSizeDocs.sizeInBytes >= maxMergeBytes)
            {
                iter.Remove();
            }
        }

        // Nothing to merge this round.
        if (sortedSizeAndDocs.Count == 0)
        {
            return null;
        }

        // We only bail if there are no deletions
        if (foundDeletes == false)
        {
            SegmentCommitInfo infoZero = sortedSizeAndDocs[0].segInfo;
            if ((maxSegmentCount != int.MaxValue && maxSegmentCount > 1 && sortedSizeAndDocs.Count <= maxSegmentCount) || (maxSegmentCount == 1 && sortedSizeAndDocs.Count == 1 && (segmentsToMerge[infoZero] != null || IsMerged(infos, infoZero, mergeContext))))
            {
                if (Verbose(mergeContext))
                {
                    Message("already merged", mergeContext);
                }

                return null;
            }
        }

        if (Verbose(mergeContext))
        {
            Message("eligible=" + sortedSizeAndDocs, mergeContext);
        }

        int startingSegmentCount = sortedSizeAndDocs.Count;
        if (forceMergeRunning)
        {
            // indexed segments partake in the force merge, they (silently) won't due to this?
            return null;
        }

        // This is the special case of merging down to one segment
        if (maxSegmentCount == 1 && totalMergeBytes < maxMergeBytes)
        {
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
            IList<SegmentCommitInfo> allOfThem = new List();
            foreach (SegmentSizeAndDocs segSizeDocs in sortedSizeAndDocs)
            {
                allOfThem.Add(segSizeDocs.segInfo);
            }

            spec.Add(new Org.Apache.Lucene.Index.MergePolicy.OneMerge(allOfThem));
            return spec;
        }

        Org.Apache.Lucene.Index.MergePolicy.MergeSpecification spec = null;
        int index = startingSegmentCount - 1;
        int resultingSegments = startingSegmentCount;
        while (true)
        {
            IList<SegmentCommitInfo> candidate = new List();
            long currentCandidateBytes = 0;
            while (index >= 0 && resultingSegments > maxSegmentCount)
            {
                SegmentCommitInfo current = sortedSizeAndDocs[index].segInfo;
                int initialCandidateSize = candidate.Count;
                long currentSegmentSize = current.SizeInBytes();
                // decrementing the index will move us to even larger segments.
                if (currentCandidateBytes + currentSegmentSize <= maxMergeBytes || initialCandidateSize < 2)
                {
                    candidate.Add(current);
                    --index;
                    currentCandidateBytes += currentSegmentSize;
                    if (initialCandidateSize > 0)
                    {
                        // by the number of segments handled - 1
                        --resultingSegments;
                    }
                }
                else
                {
                    break;
                }
            }

            int candidateSize = candidate.Count;
            // maximum allowed segment sized are permitted
            if (candidateSize > 1 && (forceMergeRunning == false || currentCandidateBytes > 0.7 * maxMergeBytes))
            {
                Org.Apache.Lucene.Index.MergePolicy.OneMerge merge = new Org.Apache.Lucene.Index.MergePolicy.OneMerge(candidate);
                if (Verbose(mergeContext))
                {
                    Message("add merge=" + SegString(mergeContext, merge.segments), mergeContext);
                }

                if (spec == null)
                {
                    spec = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
                }

                spec.Add(merge);
            }
            else
            {
                return spec;
            }
        }
    }

    public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos infos, MergeContext mergeContext)
    {
        if (Verbose(mergeContext))
        {
            Message("findForcedDeletesMerges infos=" + SegString(mergeContext, infos) + " forceMergeDeletesPctAllowed=" + forceMergeDeletesPctAllowed, mergeContext);
        }

        // NOTE: this makes BaseMergePOlicyTestCase.testFindForcedDeletesMerges work
        HashSet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        bool haveWork = false;
        int totalDelCount = 0;
        foreach (SegmentCommitInfo info in infos)
        {
            int delCount = mergeContext.NumDeletesToMerge(info);
            if (!(AssertDelCount(delCount, info)))
                Debug.Fail("AssertDelCount(delCount,info)");
            totalDelCount += delCount;
            double pctDeletes = 100 * ((double)(delCount)) / info.info.MaxDoc();
            haveWork = haveWork || (pctDeletes > forceMergeDeletesPctAllowed && !merging.Contains(info));
        }

        if (haveWork == false)
        {
            return null;
        }

        IList<SegmentSizeAndDocs> sortedInfos = GetSortedBySegmentSize(infos, mergeContext);
        IEnumerator<SegmentSizeAndDocs> iter = sortedInfos.GetEnumerator();
        while (iter.HasNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Next();
            double pctDeletes = 100 * ((double)(segSizeDocs.delCount) / (double)(segSizeDocs.maxDoc));
            if (merging.Contains(segSizeDocs.segInfo) || pctDeletes <= forceMergeDeletesPctAllowed)
            {
                iter.Remove();
            }
        }

        if (Verbose(mergeContext))
        {
            Message("eligible=" + sortedInfos, mergeContext);
        }

        return DoFindMerges(sortedInfos, maxMergedSegmentBytes, int.MaxValue, int.MaxValue, 0, GetMaxAllowedDocs(infos.TotalMaxDoc(), totalDelCount), MERGE_TYPE.FORCE_MERGE_DELETES, mergeContext, false);
    }

    internal virtual int GetMaxAllowedDocs(int totalMaxDoc, int totalDelDocs)
    {
        return Math.CeilDiv(totalMaxDoc - totalDelDocs, targetSearchConcurrency);
    }

    private long FloorSize(long bytes)
    {
        return Math.Max(floorSegmentBytes, bytes);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("[" + GetType().GetSimpleName() + ": ");
        sb.Append("maxMergeAtOnce=").Append(maxMergeAtOnce).Append(", ");
        sb.Append("maxMergedSegmentMB=").Append(maxMergedSegmentBytes / 1024 / 1024).Append(", ");
        sb.Append("floorSegmentMB=").Append(floorSegmentBytes / 1024 / 1024).Append(", ");
        sb.Append("forceMergeDeletesPctAllowed=").Append(forceMergeDeletesPctAllowed).Append(", ");
        sb.Append("segmentsPerTier=").Append(segsPerTier).Append(", ");
        sb.Append("maxCFSSegmentSizeMB=").Append(GetMaxCFSSegmentSizeMB()).Append(", ");
        sb.Append("noCFSRatio=").Append(noCFSRatio).Append(", ");
        sb.Append("deletesPctAllowed=").Append(deletesPctAllowed).Append(", ");
        sb.Append("targetSearchConcurrency=").Append(targetSearchConcurrency);
        return sb.ToString();
    }
}
