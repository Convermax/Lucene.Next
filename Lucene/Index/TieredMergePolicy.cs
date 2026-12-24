using System.Text;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Merges segments of approximately equal size, subject to an allowed number of segments per tier.
/// This is similar to <see cref="LogByteSizeMergePolicy"/>, except this merge policy is able to merge
/// non-adjacent segment. This merge policy also does not over-merge (i.e. cascade merges).
/// </para>
/// <para>
/// For normal merging, this policy first computes a "budget" of how many segments are allowed to
/// be in the index. If the index is over-budget, then the policy sorts segments by decreasing size
/// (pro-rating by percent deletes), and then finds the least-cost merge. Merge cost is measured by a
/// combination of the "skew" of the merge (size of largest segment divided by smallest segment),
/// total merge size and percent deletes reclaimed, so that merges with lower skew, smaller size and
/// those reclaiming more deletes, are favored.
/// </para>
/// <para>
/// If a merge will produce a segment that's larger than <c>SetMaxMergedSegmentMB</c>, then the
/// policy will merge fewer segments (down to 1 at once, if that one has deletions) to keep the
/// segment size under budget.
/// </para>
/// <para>
/// <b>NOTE</b>: this policy freely merges non-adjacent segments; if this is a problem, use <see cref="LogMergePolicy"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: This policy always merges by byte size of the segments, always pro-rates by
/// percent deletes
/// </para>
/// <para>
/// <b>NOTE</b> Starting with Lucene 7.5, if you call <see cref="IndexWriter.ForceMerge(int)"/> with
/// this (default) merge policy, if <c>SetMaxMergedSegmentMB</c> is in conflict with <c>maxNumSegments</c> passed to <see cref="IndexWriter.ForceMerge(int)"/> then <c>maxNumSegments</c> wins. For
/// example, if your index has 50 1 GB segments, and you have <c>SetMaxMergedSegmentMB</c> at 1024
/// (1 GB), and you call <c>forceMerge(10)</c>, the two settings are clearly in conflict. <c>TieredMergePolicy</c> will choose to break the <c>SetMaxMergedSegmentMB</c> constraint and try to
/// merge down to at most ten segments, each up to 5 * 1.25 GB in size (since an extra 25% buffer
/// increase in the expected segment size is targeted).
/// </para>
/// <para>
/// findForcedDeletesMerges should never produce segments greater than maxSegmentSize.
/// </para>
/// <para>
/// <b>NOTE</b>: This policy returns natural merges whose size is below the floor segment size for full-flush merges.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TieredMergePolicy : MergePolicy
{
    private long maxMergedSegmentBytes = 5 * 1024 * 1024 * 1024L;
    private long floorSegmentBytes = 16 * 1024 * 1024L;
    private double segsPerTier = 8.0;
    private double forceMergeDeletesPctAllowed = 10.0;
    private double deletesPctAllowed = 20.0;
    private int targetSearchConcurrency = 1;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public TieredMergePolicy()
    {
    }

    private enum MERGE_TYPE
    {
        NATURAL,
        FORCE_MERGE,
        FORCE_MERGE_DELETES
    }

    // TODO: should addIndexes do explicit merging, too?  And,
    // if user calls IW.maybeMerge "explicitly"
    /// <summary>
    /// Maximum sized segment to produce during normal merging. This setting is approximate: the
    /// estimate of the merged segment size is made by summing sizes of to-be-merged segments
    /// (compensating for percent deleted docs). Default is 5 GB.
    /// </summary>
    public virtual TieredMergePolicy SetMaxMergedSegmentMB(double v)
    {
        if (v < 0.0)
        {
            throw new ArgumentException("maxMergedSegmentMB must be >=0 (got " + v + ")");
        }

        v *= 1024 * 1024;
        maxMergedSegmentBytes = v > long.MaxValue ? long.MaxValue : (long)v;
        return this;
    }

    /// <summary>
    /// Returns the current maxMergedSegmentMB setting.
    /// </summary>
    /// <seealso cref="SetMaxMergedSegmentMB"/>
    public virtual double GetMaxMergedSegmentMB()
    {
        return maxMergedSegmentBytes / 1024.0 / 1024.0;
    }

    /// <summary>
    /// <para>
    /// Sets the maximum percentage of doc id space taken by deleted docs. The denominator includes
    /// both active and deleted documents. Lower values make the index more space efficient at the
    /// expense of increased CPU and I/O activity. Values must be between 0 and 50. Default value is
    /// 20.
    /// </para>
    /// <para>
    /// When the maximum delete percentage is lowered, the indexing thread will call for merges more
    /// often, meaning that write amplification factor will be increased. Write amplification factor
    /// measures the number of times each document in the index is written. A higher write
    /// amplification factor will lead to higher CPU and I/O activity as indicated above.
    /// </para>
    /// <para>
    /// Values below 5% can lead to exceptionally high merge cost where indexing will continuously
    /// merge nearly all segments, and select newly merged segments immediately for merging again,
    /// often forcing degenerate merge selection like singleton merges. If you venture into this dark
    /// forest, consider limiting the maximum number of concurrent merges and threads (see <see cref="ConcurrentMergeScheduler.SetMaxMergesAndThreads"/>) as a coarse attempt to bound the otherwise
    /// pathological indexing behavior.
    /// </para>
    /// </summary>
    public virtual TieredMergePolicy SetDeletesPctAllowed(double v)
    {
        if (v <= 0 || v > 50)
        {
            throw new ArgumentException("indexPctDeletedTarget must be > 0 and <= 50 (got " + v + ")");
        }

        deletesPctAllowed = v;
        return this;
    }

    /// <summary>
    /// Returns the current deletesPctAllowed setting.
    /// </summary>
    /// <seealso cref="SetDeletesPctAllowed"/>
    public virtual double GetDeletesPctAllowed()
    {
        return deletesPctAllowed;
    }

    /// <summary>
    /// Segments smaller than this size are merged more aggressively:
    ///
    /// <list type="bullet">
    /// <item><description>They are candidates for full-flush merges, in order to reduce the number of segments in
    ///       the index prior to opening a new point-in-time view of the index.</description></item>
    /// <item><description>For background merges, smaller segments are "rounded up" to this size.</description></item>
    /// </list>
    ///
    /// In both cases, this helps prevent frequent flushing of tiny segments to create a long tail of
    /// small segments in the index. Default is 16MB.
    /// </summary>
    public virtual TieredMergePolicy SetFloorSegmentMB(double v)
    {
        if (v <= 0.0)
        {
            throw new ArgumentException("floorSegmentMB must be > 0.0 (got " + v + ")");
        }

        v *= 1024 * 1024;
        floorSegmentBytes = v > long.MaxValue ? long.MaxValue : (long)v;
        return this;
    }

    /// <summary>
    /// Returns the current floorSegmentMB.
    /// </summary>
    /// <seealso cref="SetFloorSegmentMB"/>
    public virtual double GetFloorSegmentMB()
    {
        return floorSegmentBytes / (1024 * 1024.0);
    }

    internal override long MaxFullFlushMergeSize()
    {
        return floorSegmentBytes;
    }

    /// <summary>
    /// When forceMergeDeletes is called, we only merge away a segment if its delete percentage is over
    /// this threshold. Default is 10%.
    /// </summary>
    public virtual TieredMergePolicy SetForceMergeDeletesPctAllowed(double v)
    {
        if (v < 0.0 || v > 100.0)
        {
            throw new ArgumentException("forceMergeDeletesPctAllowed must be between 0.0 and 100.0 inclusive (got " + v + ")");
        }

        forceMergeDeletesPctAllowed = v;
        return this;
    }

    /// <summary>
    /// Returns the current forceMergeDeletesPctAllowed setting.
    /// </summary>
    /// <seealso cref="SetForceMergeDeletesPctAllowed"/>
    public virtual double GetForceMergeDeletesPctAllowed()
    {
        return forceMergeDeletesPctAllowed;
    }

    /// <summary>
    /// <para>
    /// Sets the allowed number of segments per tier. Smaller values mean more merging but fewer
    /// segments.
    /// </para>
    /// <para>
    /// Default is 8.0.
    /// </para>
    /// </summary>
    public virtual TieredMergePolicy SetSegmentsPerTier(double v)
    {
        if (v < 2.0)
        {
            throw new ArgumentException("segmentsPerTier must be >= 2.0 (got " + v + ")");
        }

        segsPerTier = v;
        return this;
    }

    /// <summary>
    /// Returns the current segmentsPerTier setting.
    /// </summary>
    /// <seealso cref="SetSegmentsPerTier"/>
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

    /// <summary>
    /// Segment summary -- size and doc count -- for use when selecting merges.
    /// </summary>
    /// <param name = "segInfo">segment this wraps</param>
    /// <param name = "sizeInBytes">size of all segment files in bytes</param>
    /// <param name = "delCount">number of deleted documents in this segment</param>
    /// <param name = "maxDoc">maxDoc in this segment</param>
    /// <param name = "name">name of the segment</param>
    internal record SegmentSizeAndDocs(SegmentCommitInfo segInfo, long sizeInBytes, int delCount, int maxDoc, string name)
    {
        /// <summary>
        /// Creates a new SegmentSizeAndDocs from an info, the byte size and deleted doc count
        /// </summary>
        public SegmentSizeAndDocs(SegmentCommitInfo info, long sizeInBytes, int segDelCount) : this(info, sizeInBytes, segDelCount, info.info.MaxDoc(), info.info.name)
        {
        }
    }

    /// <summary>
    /// Holds score and explanation for a single candidate merge.
    /// </summary>
    internal abstract class MergeScore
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
        IList<SegmentSizeAndDocs> sortedBySize = new List<SegmentSizeAndDocs>();
        foreach (SegmentCommitInfo info in infos)
        {
            sortedBySize.Add(new SegmentSizeAndDocs(info, Size(info, mergeContext), mergeContext.NumDeletesToMerge(info)));
        }

        sortedBySize.Sort(WrapperUtils.Create<SegmentSizeAndDocs>((o1, o2) =>
        {
            // Sort by largest size:
            int cmp = o2.sizeInBytes.CompareTo(o1.sizeInBytes);
            if (cmp == 0)
            {
                cmp = string.CompareOrdinal(o1.name, o2.name);
            }

            return cmp;
        }));
        return sortedBySize;
    }

    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos infos, MergeContext mergeContext)
    {
        ISet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        // Compute total index bytes & print details about the index
        long totIndexBytes = 0;
        long minSegmentBytes = long.MaxValue;
        int totalDelDocs = 0;
        int totalMaxDoc = 0;
        long mergingBytes = 0;
        List<SegmentSizeAndDocs> toRemove = new List<SegmentSizeAndDocs>();
        IList<SegmentSizeAndDocs> sortedInfos = GetSortedBySegmentSize(infos, mergeContext);
        IEnumerator<SegmentSizeAndDocs> iter = sortedInfos.GetEnumerator();
        while (iter.MoveNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Current;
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

                Message("  seg=" + SegString(mergeContext, Collections.Singleton(segSizeDocs.segInfo)) + " size=" + String.Format(Locale.ROOT, "{0:F3}", segBytes / 1024.0 / 1024.0) + " MB" + extra, mergeContext);
            }

            if (merging.Contains(segSizeDocs.segInfo))
            {
                mergingBytes += segSizeDocs.sizeInBytes;
                toRemove.Add(segSizeDocs);
                //iter.Remove();
                // if this segment is merging, then its deletes are being reclaimed already.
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

        foreach (var item in toRemove)
        {
            sortedInfos.Remove(item);
        }
        if (Asserts.Enabled && !(totalMaxDoc >= 0))
            throw new InvalidOperationException("totalMaxDoc>=0");
        if (Asserts.Enabled && !(totalDelDocs >= 0))
            throw new InvalidOperationException("totalDelDocs>=0");
        double totalDelPct = 100 * (double)totalDelDocs / totalMaxDoc;
        int allowedDelCount = (int)(deletesPctAllowed * totalMaxDoc / 100);
        // If we have too-large segments, grace them out of the maximum segment count
        // If we're above certain thresholds of deleted docs, we can merge very large segments.
        int tooBigCount = 0;
        // We relax merging for the bigger segments for concurrency reasons, as we want to have several
        // segments on the highest tier without over-merging on the lower tiers.
        int concurrencyCount = 0;
        iter = sortedInfos.GetEnumerator();
        toRemove = new List<SegmentSizeAndDocs>();
        double allowedSegCount = 0;
        // remove large segments from consideration under two conditions.
        // 1> Overall percent deleted docs relatively small and this segment is larger than 50%
        // maxSegSize
        // 2> overall percent deleted docs large and this segment is large and has few deleted docs
        while (iter.MoveNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Current;
            double segDelPct = 100 * (double)segSizeDocs.delCount / (double)segSizeDocs.maxDoc;
            if (segSizeDocs.sizeInBytes > maxMergedSegmentBytes / 2 && (totalDelPct <= deletesPctAllowed || segDelPct <= deletesPctAllowed))
            {
                //iter.Remove();
                toRemove.Add(segSizeDocs);
                tooBigCount++;
                totIndexBytes -= segSizeDocs.sizeInBytes;
                allowedDelCount -= segSizeDocs.delCount;
            }
            else if (concurrencyCount + tooBigCount < targetSearchConcurrency - 1)
            {
                // Make sure we count a whole segment for the first targetSearchConcurrency-1 segments to
                // avoid over merging on the lower levels.
                concurrencyCount++;
                allowedSegCount++;
                totIndexBytes -= segSizeDocs.sizeInBytes;
            }
        }
        foreach (var item in toRemove)
        {
            sortedInfos.Remove(item);
        }

        allowedDelCount = Math.Max(0, allowedDelCount);
        int mergeFactor = (int)segsPerTier;
        // Compute max allowed segments for the remainder of the index
        long levelSize = Math.Max(minSegmentBytes, floorSegmentBytes);
        long bytesLeft = totIndexBytes;
        while (true)
        {
            double segCountLevel = bytesLeft / (double)levelSize;
            if (segCountLevel < segsPerTier || levelSize == maxMergedSegmentBytes)
            {
                allowedSegCount += Math.Ceiling(segCountLevel);
                break;
            }

            allowedSegCount += segsPerTier;
            bytesLeft -= Convert.ToInt64(segsPerTier * levelSize);
            levelSize = Math.Min(maxMergedSegmentBytes, levelSize * mergeFactor);
        }

        // allowedSegCount may occasionally be less than segsPerTier
        // if segment sizes are below the floor size
        allowedSegCount = Math.Max(allowedSegCount, segsPerTier);
        // No need to merge if the total number of segments (including too big segments) is less than or
        // equal to the target search concurrency.
        allowedSegCount = Math.Max(allowedSegCount, targetSearchConcurrency - tooBigCount);
        int allowedDocCount = GetMaxAllowedDocs(totalMaxDoc, totalDelDocs);
        if (Verbose(mergeContext) && tooBigCount > 0)
        {
            Message("  allowedSegmentCount=" + allowedSegCount + " vs count=" + infos.Count() + " (eligible count=" + sortedInfos.Count() + ") tooBigCount= " + tooBigCount + "  allowedDocCount=" + allowedDocCount + " vs doc count=" + infos.TotalMaxDoc(), mergeContext);
        }

        return DoFindMerges(sortedInfos, maxMergedSegmentBytes, mergeFactor, (int)allowedSegCount, allowedDelCount, allowedDocCount, MERGE_TYPE.NATURAL, mergeContext, mergingBytes >= maxMergedSegmentBytes);
    }

    private MergePolicy.MergeSpecification DoFindMerges(IList<SegmentSizeAndDocs> sortedEligibleInfos, long maxMergedSegmentBytes, int mergeFactor, int allowedSegCount, int allowedDelCount, int allowedDocCount, MERGE_TYPE mergeType, MergeContext mergeContext, bool maxMergeIsRunning)
    {
        IList<SegmentSizeAndDocs> sortedEligible = new List<SegmentSizeAndDocs>(sortedEligibleInfos);
        Dictionary<SegmentCommitInfo, SegmentSizeAndDocs> segInfosSizes = new Dictionary<SegmentCommitInfo, SegmentSizeAndDocs>();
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
        HashSet<SegmentCommitInfo> toBeMerged = new HashSet<SegmentCommitInfo>();
        MergePolicy.MergeSpecification spec = null;
        // Cycle to possibly select more than one merge:
        // The trigger point for total deleted documents in the index leads to a bunch of large segment
        // merges at the same time. So only put one large merge in the list of merges per cycle. We'll
        // pick up another
        // merge next time around.
        bool haveOneLargeMerge = false;
        while (true)
        {
            // Gather eligible segments for merging, ie segments
            // not already being merged and not already picked (by
            // prior iteration of this loop) for merging:
            // Remove ineligible segments. These are either already being merged or already picked by
            // prior iterations
            List<SegmentSizeAndDocs> toRemove = new List<SegmentSizeAndDocs>();
            IEnumerator<SegmentSizeAndDocs> iter = sortedEligible.GetEnumerator();
            while (iter.MoveNext())
            {
                SegmentSizeAndDocs segSizeDocs = iter.Current;
                if (toBeMerged.Contains(segSizeDocs.segInfo))
                {
                    toRemove.Add(segSizeDocs);
                    //iter.Remove();
                }
            }
            foreach (var item in toRemove)
            {
                sortedEligible.Remove(item);
            }

            if (Verbose(mergeContext))
            {
                Message("  allowedSegmentCount=" + allowedSegCount + " vs count=" + originalSortedSize + " (eligible count=" + sortedEligible.Count + ")", mergeContext);
            }

            if (sortedEligible.Count == 0)
            {
                return spec;
            }

            int remainingDelCount = sortedEligible.Stream().MapToInt((c) => c.delCount).Sum();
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
                IList<SegmentCommitInfo> candidate = new List<SegmentCommitInfo>();
                bool hitTooLarge = false;
                long bytesThisMerge = 0;
                long docCountThisMerge = 0;
                for (int idx = startIdx; idx < sortedEligible.Count && (candidate.Count < mergeFactor || bytesThisMerge < floorSegmentBytes) && bytesThisMerge < maxMergedSegmentBytes && (bytesThisMerge < floorSegmentBytes || docCountThisMerge <= allowedDocCount); idx++)
                {
                    SegmentSizeAndDocs segSizeDocs = sortedEligible[idx];
                    long segBytes = segSizeDocs.sizeInBytes;
                    int segDocCount = segSizeDocs.maxDoc - segSizeDocs.delCount;
                    if (bytesThisMerge + segBytes > maxMergedSegmentBytes || (bytesThisMerge > floorSegmentBytes && docCountThisMerge + segDocCount > allowedDocCount))
                    {
                        // Only set hitTooLarge when reaching the maximum byte size, as this will create
                        // segments of the maximum size which will no longer be eligible for merging for a long
                        // time (until they accumulate enough deletes).
                        hitTooLarge |= bytesThisMerge + segBytes > maxMergedSegmentBytes;
                        // We should never have something coming in that _cannot_ be merged, so handle
                        // singleton merges
                        if (candidate.Count > 0)
                        {
                            // NOTE: we continue, so that we can try
                            // "packing" smaller segments into this merge
                            // to see if we can get closer to the max
                            // size; this in general is not perfect since
                            // this is really "bin packing" and we'd have
                            // to try different permutations.
                            continue;
                        }
                    }

                    candidate.Add(segSizeDocs.segInfo);
                    bytesThisMerge += segBytes;
                    docCountThisMerge += segDocCount;
                }

                // We should never see an empty candidate: we iterated over maxMergeAtOnce
                // segments, and already pre-excluded the too-large segments:
                if (Asserts.Enabled && !(candidate.Count > 0))
                    throw new InvalidOperationException("candidate.Count>0");
                SegmentSizeAndDocs maxCandidateSegmentSize = segInfosSizes[candidate[0]];
                if (hitTooLarge == false && mergeType == MERGE_TYPE.NATURAL && bytesThisMerge < maxCandidateSegmentSize.sizeInBytes * 1.5 && maxCandidateSegmentSize.delCount < maxCandidateSegmentSize.maxDoc * deletesPctAllowed / 100)
                {
                    // Ignore any merge where the resulting segment is not at least 50% larger than the
                    // biggest input segment.
                    // Otherwise we could run into pathological O(N^2) merging where merges keep rewriting
                    // again and again the biggest input segment into a segment that is barely bigger.
                    // The only exception we make is when the merge would reclaim lots of deletes in the
                    // biggest segment. This is important for cases when lots of documents get deleted at once
                    // without introducing new segments of a similar size for instance.
                    continue;
                }

                // A singleton merge with no deletes makes no sense. We can get here when forceMerge is
                // looping around...
                if (candidate.Count == 1 && maxCandidateSegmentSize.delCount == 0)
                {
                    continue;
                }

                // If we didn't find a too-large merge and have a list of candidates
                // whose length is less than the merge factor, it means we are reaching
                // the tail of the list of segments and will only find smaller merges.
                // Stop here.
                if (bestScore != null && hitTooLarge == false && candidate.Count < mergeFactor)
                {
                    break;
                }

                MergeScore score = Score(candidate, hitTooLarge, segInfosSizes);
                if (Verbose(mergeContext))
                {
                    Message("  maybe=" + SegString(mergeContext, candidate) + " score=" + score.GetScore() + " " + score.GetExplanation() + " tooLarge=" + hitTooLarge + " size=" + String.Format(Locale.ROOT, "{0:F3} MB", bytesThisMerge / 1024.0 / 1024.0), mergeContext);
                }

                if ((bestScore == null || score.GetScore() < bestScore.GetScore()) && (!hitTooLarge || !maxMergeIsRunning))
                {
                    best = candidate;
                    bestScore = score;
                    bestTooLarge = hitTooLarge;
                    bestMergeBytes = bytesThisMerge;
                }
            }

            if (best == null)
            {
                return spec;
            }

            // The mergeType == FORCE_MERGE_DELETES behaves as the code does currently and can create a
            // large number of
            // concurrent big merges. If we make findForcedDeletesMerges behave as findForcedMerges and
            // cycle through
            // we should remove this.
            if (haveOneLargeMerge == false || bestTooLarge == false || mergeType == MERGE_TYPE.FORCE_MERGE_DELETES)
            {
                haveOneLargeMerge |= bestTooLarge;
                if (spec == null)
                {
                    spec = new MergePolicy.MergeSpecification();
                }

                MergePolicy.OneMerge merge = new MergePolicy.OneMerge(best);
                spec.Add(merge);
                if (Verbose(mergeContext))
                {
                    Message("  add merge=" + SegString(mergeContext, merge.segments) + " size=" + String.Format(Locale.ROOT, "{0:F3} MB", bestMergeBytes / 1024.0 / 1024.0) + " score=" + String.Format(Locale.ROOT, "{0:F3}", bestScore.GetScore()) + " " + bestScore.GetExplanation() + (bestTooLarge ? " [max merge]" : ""), mergeContext);
                }
            }

            // whether we're going to return this list in the spec of not, we need to remove it from
            // consideration on the next loop.
            toBeMerged.AddAll(best);
        }
    }

    /// <summary>
    /// Expert: scores one merge
    /// </summary>
    internal virtual MergeScore Score(IList<SegmentCommitInfo> candidate, bool hitTooLarge, Dictionary<SegmentCommitInfo, SegmentSizeAndDocs> segmentsSizes)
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

        // Roughly measure "skew" of the merge, i.e. how
        // "balanced" the merge is (whether the segments are
        // about the same size), which can range from
        // 1.0/numSegsBeingMerged (good) to 1.0 (poor). Heavily
        // lopsided merges (skew near 1.0) is no good; it means
        // O(N^2) merge cost over time:
        double skew;
        if (hitTooLarge)
        {
            // Pretend the merge has perfect skew; skew doesn't
            // matter in this case because this merge will not
            // "cascade" and so it cannot lead to N^2 merge cost
            // over time:
            int mergeFactor = (int)segsPerTier;
            skew = 1.0 / mergeFactor;
        }
        else
        {
            skew = ((double)FloorSize(segmentsSizes[candidate[0]].sizeInBytes)) / totAfterMergeBytesFloored;
        }

        // Strongly favor merges with less skew (smaller
        // mergeScore is better):
        double mergeScore = skew;
        // Gently favor smaller merges over bigger ones.  We
        // don't want to make this exponent too large else we
        // can end up doing poor merges of small segments in
        // order to avoid the large merges:
        mergeScore *= Math.Pow((double)totAfterMergeBytes, 0.05);
        // Strongly favor merges that reclaim deletes:
        double nonDelRatio = ((double)totAfterMergeBytes) / totBeforeMergeBytes;
        mergeScore *= Math.Pow(nonDelRatio, 2);
        double finalMergeScore = mergeScore;
        return new AnonymousMergeScore(finalMergeScore, skew, nonDelRatio);
    }

    private sealed class AnonymousMergeScore : MergeScore
    {
        internal override double GetScore()
        {
            return finalMergeScore;
        }

        internal override string GetExplanation()
        {
            return "skew=" + String.Format(Locale.ROOT, "{0:F3}", skew) + " nonDelRatio=" + String.Format(Locale.ROOT, "{0:F3}", nonDelRatio);
        }

        private readonly double finalMergeScore;
        private readonly // Roughly measure "skew" of the merge, i.e. how
        // "balanced" the merge is (whether the segments are
        // about the same size), which can range from
        // 1.0/numSegsBeingMerged (good) to 1.0 (poor). Heavily
        // lopsided merges (skew near 1.0) is no good; it means
        // O(N^2) merge cost over time:
        double skew;
        private readonly // Strongly favor merges that reclaim deletes:
        double nonDelRatio;
        public AnonymousMergeScore(double finalMergeScore, // Roughly measure "skew" of the merge, i.e. how
        // "balanced" the merge is (whether the segments are
        // about the same size), which can range from
        // 1.0/numSegsBeingMerged (good) to 1.0 (poor). Heavily
        // lopsided merges (skew near 1.0) is no good; it means
        // O(N^2) merge cost over time:
        double skew, // Strongly favor merges that reclaim deletes:
        double nonDelRatio)
        {
            this.finalMergeScore = finalMergeScore;
            this.skew = skew;
            this.nonDelRatio = nonDelRatio;
        }
    }

    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos infos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        if (Verbose(mergeContext))
        {
            Message("findForcedMerges maxSegmentCount=" + maxSegmentCount + " infos=" + SegString(mergeContext, infos) + " segmentsToMerge=" + JavaText.Format(segmentsToMerge), mergeContext);
        }

        IList<SegmentSizeAndDocs> sortedSizeAndDocs = GetSortedBySegmentSize(infos, mergeContext);
        long totalMergeBytes = 0;
        ISet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        // Trim the list down, remove if we're respecting max segment size and it's not original.
        // Presumably it's been merged before and is close enough to the max segment size we
        // shouldn't add it in again.
        List<SegmentSizeAndDocs> toRemove = new List<SegmentSizeAndDocs>();
        IEnumerator<SegmentSizeAndDocs> iter = sortedSizeAndDocs.GetEnumerator();
        bool forceMergeRunning = false;
        while (iter.MoveNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Current;
            bool? isOriginal = segmentsToMerge.GetValueOrDefaultNullable(segSizeDocs.segInfo);
            if (isOriginal == null)
            {
                toRemove.Add(segSizeDocs);
                //iter.Remove();
            }
            else
            {
                if (merging.Contains(segSizeDocs.segInfo))
                {
                    forceMergeRunning = true;
                    toRemove.Add(segSizeDocs);
                    //iter.Remove();
                }
                else
                {
                    totalMergeBytes += segSizeDocs.sizeInBytes;
                }
            }
        }
        foreach (var item in toRemove)
        {
            sortedSizeAndDocs.Remove(item);
        }

        long maxMergeBytes = maxMergedSegmentBytes;
        // Set the maximum segment size based on how many segments have been specified.
        if (maxSegmentCount == 1)
        {
            maxMergeBytes = long.MaxValue;
        }
        else if (maxSegmentCount != int.MaxValue)
        {
            maxMergeBytes = Math.Max((long)((double)totalMergeBytes / (double)maxSegmentCount), maxMergedSegmentBytes);
            // Fudge this up a bit so we have a better chance of not having to do a second pass of merging
            // to get
            // down to the requested target segment count. If we use the exact size, it's almost
            // guaranteed
            // that the segments selected below won't fit perfectly and we'll be left with more segments
            // than
            // we want and have to re-merge in the code at the bottom of this method.
            maxMergeBytes = (long)((double)maxMergeBytes * 1.25);
        }
        toRemove = new List<SegmentSizeAndDocs>();
        iter = sortedSizeAndDocs.GetEnumerator();
        bool foundDeletes = false;
        while (iter.MoveNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Current;
            bool isOriginal = segmentsToMerge[segSizeDocs.segInfo];
            if (segSizeDocs.delCount != 0)
            {
                // This is forceMerge; all segments with deleted docs should be merged.
                if (isOriginal)
                {
                    foundDeletes = true;
                }

                continue;
            }

            // Let the scoring handle whether to merge large segments.
            if (maxSegmentCount == int.MaxValue && isOriginal == false)
            {
                //iter.Remove();
                toRemove.Add(segSizeDocs);
            }

            // Don't try to merge a segment with no deleted docs that's over the max size.
            if (maxSegmentCount != int.MaxValue && segSizeDocs.sizeInBytes >= maxMergeBytes)
            {
                //iter.Remove();
                toRemove.Add(segSizeDocs);
            }
        }

        foreach (var item in toRemove)
        {
            sortedSizeAndDocs.Remove(item);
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
            if ((maxSegmentCount != int.MaxValue && maxSegmentCount > 1 && sortedSizeAndDocs.Count <= maxSegmentCount) || (maxSegmentCount == 1 && sortedSizeAndDocs.Count == 1 && (segmentsToMerge.ContainsKey(infoZero) || IsMerged(infos, infoZero, mergeContext))))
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
            Message("eligible=" + JavaText.Format(sortedSizeAndDocs), mergeContext);
        }

        int startingSegmentCount = sortedSizeAndDocs.Count;
        if (forceMergeRunning)
        {
            // hmm this is a little dangerous -- if a user kicks off a forceMerge, it is taking forever,
            // lots of
            // new indexing/segments happened since, and they want to kick off another to ensure those
            // newly
            // indexed segments partake in the force merge, they (silently) won't due to this?
            return null;
        }

        // This is the special case of merging down to one segment
        if (maxSegmentCount == 1 && totalMergeBytes < maxMergeBytes)
        {
            MergePolicy.MergeSpecification mergespec = new MergePolicy.MergeSpecification();
            IList<SegmentCommitInfo> allOfThem = new List<SegmentCommitInfo>();
            foreach (SegmentSizeAndDocs segSizeDocs in sortedSizeAndDocs)
            {
                allOfThem.Add(segSizeDocs.segInfo);
            }

            mergespec.Add(new MergePolicy.OneMerge(allOfThem));
            return mergespec;
        }

        MergePolicy.MergeSpecification spec = null;
        int index = startingSegmentCount - 1;
        int resultingSegments = startingSegmentCount;
        while (true)
        {
            IList<SegmentCommitInfo> candidate = new List<SegmentCommitInfo>();
            long currentCandidateBytes = 0L;
            while (index >= 0 && resultingSegments > maxSegmentCount)
            {
                SegmentCommitInfo current = sortedSizeAndDocs[index].segInfo;
                int initialCandidateSize = candidate.Count;
                long currentSegmentSize = current.SizeInBytes();
                // We either add to the bin because there's space or because the it is the smallest possible
                // bin since
                // decrementing the index will move us to even larger segments.
                if (currentCandidateBytes + currentSegmentSize <= maxMergeBytes || initialCandidateSize < 2)
                {
                    candidate.Add(current);
                    --index;
                    currentCandidateBytes += currentSegmentSize;
                    if (initialCandidateSize > 0)
                    {
                        // Any merge that handles two or more segments reduces the resulting number of segments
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
            // While a force merge is running, only merges that cover the maximum allowed number of
            // segments or that create a segment close to the
            // maximum allowed segment sized are permitted
            if (candidateSize > 1 && (forceMergeRunning == false || currentCandidateBytes > 0.7 * maxMergeBytes))
            {
                MergePolicy.OneMerge merge = new MergePolicy.OneMerge(candidate);
                if (Verbose(mergeContext))
                {
                    Message("add merge=" + SegString(mergeContext, merge.segments), mergeContext);
                }

                if (spec == null)
                {
                    spec = new MergePolicy.MergeSpecification();
                }

                spec.Add(merge);
            }
            else
            {
                return spec;
            }
        }
    }

    public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos infos, MergeContext mergeContext)
    {
        if (Verbose(mergeContext))
        {
            Message("findForcedDeletesMerges infos=" + SegString(mergeContext, infos) + " forceMergeDeletesPctAllowed=" + forceMergeDeletesPctAllowed, mergeContext);
        }

        // First do a quick check that there's any work to do.
        // NOTE: this makes BaseMergePOlicyTestCase.testFindForcedDeletesMerges work
        ISet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        bool haveWork = false;
        int totalDelCount = 0;
        foreach (SegmentCommitInfo info in infos)
        {
            int delCount = mergeContext.NumDeletesToMerge(info);
            if (Asserts.Enabled && !AssertDelCount(delCount, info))
                throw new InvalidOperationException("AssertDelCount(delCount,info)");
            totalDelCount += delCount;
            double pctDeletes = 100.0 * ((double)delCount) / info.info.MaxDoc();
            haveWork = haveWork || (pctDeletes > forceMergeDeletesPctAllowed && !merging.Contains(info));
        }

        if (haveWork == false)
        {
            return null;
        }

        IList<SegmentSizeAndDocs> sortedInfos = GetSortedBySegmentSize(infos, mergeContext);
        IEnumerator<SegmentSizeAndDocs> iter = sortedInfos.GetEnumerator();
        List<SegmentSizeAndDocs> toRemove = new List<SegmentSizeAndDocs>();

        while (iter.MoveNext())
        {
            SegmentSizeAndDocs segSizeDocs = iter.Current;
            double pctDeletes = 100.0 * ((double)segSizeDocs.delCount / (double)segSizeDocs.maxDoc);
            if (merging.Contains(segSizeDocs.segInfo) || pctDeletes <= forceMergeDeletesPctAllowed)
            {
                toRemove.Add(segSizeDocs);
                //iter.Remove();
            }
        }

        foreach (var item in toRemove)
        {
            sortedInfos.Remove(item);
        }

        if (Verbose(mergeContext))
        {
            Message("eligible=" + JavaText.Format(sortedInfos), mergeContext);
        }

        return DoFindMerges(sortedInfos, maxMergedSegmentBytes, int.MaxValue, int.MaxValue, 0, GetMaxAllowedDocs(infos.TotalMaxDoc(), totalDelCount), MERGE_TYPE.FORCE_MERGE_DELETES, mergeContext, false);
    }

    internal virtual int GetMaxAllowedDocs(int totalMaxDoc, int totalDelDocs)
    {
        return MathUtils.CeilDiv(totalMaxDoc - totalDelDocs, targetSearchConcurrency);
    }

    private long FloorSize(long bytes)
    {
        return Math.Max(floorSegmentBytes, bytes);
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("[" + GetType().GetSimpleName() + ": ");
        sb.Append("maxMergedSegmentMB=").Append(JavaText.Format(maxMergedSegmentBytes / 1024.0 / 1024.0)).Append(", ");
        sb.Append("floorSegmentMB=").Append(JavaText.Format(floorSegmentBytes / 1024.0 / 1024.0)).Append(", ");
        sb.Append("forceMergeDeletesPctAllowed=").Append(JavaText.Format(forceMergeDeletesPctAllowed)).Append(", ");
        sb.Append("segmentsPerTier=").Append(JavaText.Format(segsPerTier)).Append(", ");
        sb.Append("deletesPctAllowed=").Append(JavaText.Format(deletesPctAllowed)).Append(", ");
        sb.Append("targetSearchConcurrency=").Append(targetSearchConcurrency);
        return sb.ToString();
    }
}
