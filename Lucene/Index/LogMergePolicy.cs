using System.Text;

namespace Lucene.Index;

/// <summary>
/// <para>
/// This class implements a <see cref="MergePolicy"/> that tries to merge segments into levels of
/// exponentially increasing size, where each level has fewer segments than the value of the merge
/// factor. Whenever extra segments (beyond the merge factor upper bound) are encountered, all
/// segments within the level are merged. You can get or set the merge factor using <c>GetMergeFactor()</c> and <c>SetMergeFactor(int)</c> respectively.
/// </para>
/// <para>
/// This class is abstract and requires a subclass to define the <c>Size</c> method which
/// specifies how a segment's size is determined. <see cref="LogDocMergePolicy"/> is one subclass that
/// measures size by document count in the segment. <see cref="LogByteSizeMergePolicy"/> is another
/// subclass that measures size as the total byte size of the file(s) for the segment.
/// </para>
/// <para>
/// <b>NOTE</b>: This policy returns natural merges whose size is below the minimum merge size for full-flush merges.
/// </para>
/// </summary>
public abstract class LogMergePolicy : MergePolicy
{
    /// <summary>
    /// Defines the allowed range of log(size) for each level. A level is computed by taking the max
    /// segment log size, minus LEVEL_LOG_SPAN, and finding all segments falling within that range.
    /// </summary>
    public static readonly double LEVEL_LOG_SPAN = 0.75;
    /// <summary>
    /// Default merge factor, which is how many segments are merged at a time
    /// </summary>
    public static readonly int DEFAULT_MERGE_FACTOR = 10;
    /// <summary>
    /// Default maximum segment size. A segment of this size or larger will never be merged. See
    /// <c>SetMaxMergeDocs</c>.
    /// </summary>
    public static readonly int DEFAULT_MAX_MERGE_DOCS = int.MaxValue;
    /// <summary>
    /// How many segments to merge at a time.
    /// </summary>
    protected int mergeFactor = DEFAULT_MERGE_FACTOR;
    /// <summary>
    /// Any segments whose size is smaller than this value will be candidates for full-flush merges and
    /// merged more aggressively.
    /// </summary>
    protected internal long minMergeSize;
    /// <summary>
    /// If the size of a segment exceeds this value then it will never be merged.
    /// </summary>
    internal long maxMergeSize;
    // Although the core MPs set it explicitly, we must default in case someone
    // out there wrote his own LMP ...
    /// <summary>
    /// If the size of a segment exceeds this value then it will never be merged during <see cref="IndexWriter.ForceMerge(int)"/>.
    /// </summary>
    protected long maxMergeSizeForForcedMerge = long.MaxValue;
    /// <summary>
    /// If a segment has more than this many documents then it will never be merged.
    /// </summary>
    protected internal int maxMergeDocs = DEFAULT_MAX_MERGE_DOCS;
    /// <summary>
    /// If true, we pro-rate a segment's size by the percentage of non-deleted documents.
    /// </summary>
    protected bool calibrateSizeByDeletes = true;
    /// <summary>
    /// Target search concurrency. This merge policy will avoid creating segments that have more than
    /// <c>maxDoc / targetSearchConcurrency</c> documents.
    /// </summary>
    protected int targetSearchConcurrency = 1;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public LogMergePolicy()
    {
    }

    /// <summary>
    /// Returns the number of segments that are merged at once and also controls the total number of
    /// segments allowed to accumulate in the index.
    /// </summary>
    public virtual int GetMergeFactor()
    {
        return mergeFactor;
    }

    /// <summary>
    /// Determines how often segment indices are merged by addDocument(). With smaller values, less RAM
    /// is used while indexing, and searches are faster, but indexing speed is slower. With larger
    /// values, more RAM is used during indexing, and while searches is slower, indexing is faster.
    /// Thus larger values (<c>&gt; 10</c>) are best for batch index creation, and smaller values (<c>&lt; 1 0</c> ) for  indices  that  are  interactively  maintained.
    /// </summary>
    public virtual void SetMergeFactor(int mergeFactor)
    {
        if (mergeFactor < 2)
            throw new ArgumentException("mergeFactor cannot be less than 2");
        this.mergeFactor = mergeFactor;
    }

    /// <summary>
    /// Sets whether the segment size should be calibrated by the number of deletes when choosing
    /// segments for merge.
    /// </summary>
    public virtual void SetCalibrateSizeByDeletes(bool calibrateSizeByDeletes)
    {
        this.calibrateSizeByDeletes = calibrateSizeByDeletes;
    }

    /// <summary>
    /// Returns true if the segment size should be calibrated by the number of deletes when choosing
    /// segments for merge.
    /// </summary>
    public virtual bool GetCalibrateSizeByDeletes()
    {
        return calibrateSizeByDeletes;
    }

    /// <summary>
    /// <para>
    /// Sets the target search concurrency. This prevents creating segments that are bigger than
    /// maxDoc/targetSearchConcurrency, which in turn makes the work parallelizable into
    /// targetSearchConcurrency slices of similar doc counts.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> Configuring a value greater than 1 will increase the number of segments in the
    /// index linearly with the value of <c>targetSearchConcurrency</c> and also increase write
    /// amplification.
    /// </para>
    /// </summary>
    public virtual void SetTargetSearchConcurrency(int targetSearchConcurrency)
    {
        if (targetSearchConcurrency < 1)
        {
            throw new ArgumentException("targetSearchConcurrency must be >= 1 (got " + targetSearchConcurrency + ")");
        }

        this.targetSearchConcurrency = targetSearchConcurrency;
    }

    /// <summary>
    /// Returns the target search concurrency.
    /// </summary>
    public virtual int GetTargetSearchConcurrency()
    {
        return targetSearchConcurrency;
    }

    /// <summary>
    /// Return the number of documents in the provided <see cref="SegmentCommitInfo"/>, pro-rated by
    /// percentage of non-deleted documents if <see cref="SetCalibrateSizeByDeletes"/> is set.
    /// </summary>
    protected internal virtual long SizeDocs(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        if (calibrateSizeByDeletes)
        {
            int delCount = mergeContext.NumDeletesToMerge(info);
            if (Asserts.Enabled && !AssertDelCount(delCount, info))
                throw new InvalidOperationException("AssertDelCount(delCount,info)");
            return (info.info.MaxDoc() - (long)delCount);
        }
        else
        {
            return info.info.MaxDoc();
        }
    }

    /// <summary>
    /// Return the byte size of the provided <see cref="SegmentCommitInfo"/>, pro-rated by percentage of
    /// non-deleted documents if <see cref="SetCalibrateSizeByDeletes"/> is set.
    /// </summary>
    protected virtual long SizeBytes(SegmentCommitInfo info, IMergeContext mergeContext)
    {
        if (calibrateSizeByDeletes)
        {
            return base.Size(info, mergeContext);
        }

        return info.SizeInBytes();
    }

    /// <summary>
    /// Returns true if the number of segments eligible for merging is less than or equal to the
    /// specified <c>maxNumSegments</c>.
    /// </summary>
    protected virtual bool IsMerged(SegmentInfos infos, int maxNumSegments, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        int numSegments = infos.Count();
        int numToMerge = 0;
        SegmentCommitInfo mergeInfo = null;
        bool segmentIsOriginal = false;
        for (int i = 0; i < numSegments && numToMerge <= maxNumSegments; i++)
        {
            SegmentCommitInfo info = infos.Info(i);
            bool? isOriginal = segmentsToMerge.GetValueOrDefaultNullable(info);
            if (isOriginal != null)
            {
                segmentIsOriginal = isOriginal.Value;
                numToMerge++;
                mergeInfo = info;
            }
        }

        return numToMerge <= maxNumSegments && (numToMerge != 1 || !segmentIsOriginal || IsMerged(infos, mergeInfo, mergeContext));
    }

    internal override long MaxFullFlushMergeSize()
    {
        return minMergeSize;
    }

    /// <summary>
    /// Returns the merges necessary to merge the index, taking the max merge size or max merge docs
    /// into consideration. This method attempts to respect the <c>maxNumSegments</c> parameter,
    /// however it might be, due to size constraints, that more than that number of segments will
    /// remain in the index. Also, this method does not guarantee that exactly <c>maxNumSegments</c>
    /// will remain, but &lt;= that number.
    /// </summary>
    private MergePolicy.MergeSpecification FindForcedMergesSizeLimit(SegmentInfos infos, int last, IMergeContext mergeContext)
    {
        MergePolicy.MergeSpecification spec = new MergePolicy.MergeSpecification();
        IList<SegmentCommitInfo> segments = infos.AsList();
        int start = last - 1;
        while (start >= 0)
        {
            SegmentCommitInfo info = infos.Info(start);
            if (Size(info, mergeContext) > maxMergeSizeForForcedMerge || SizeDocs(info, mergeContext) > maxMergeDocs)
            {
                if (Verbose(mergeContext))
                {
                    Message("findForcedMergesSizeLimit: skip segment=" + info + ": size is > maxMergeSize (" + maxMergeSizeForForcedMerge + ") or sizeDocs is > maxMergeDocs (" + maxMergeDocs + ")", mergeContext);
                }

                // need to skip that segment + add a merge for the 'right' segments,
                // unless there is only 1 which is merged.
                if (last - start - 1 > 1 || (start != last - 1 && !IsMerged(infos, infos.Info(start + 1), mergeContext)))
                {
                    // there is more than 1 segment to the right of
                    // this one, or a mergeable single segment.
                    spec.Add(new MergePolicy.OneMerge(segments.SubList(start + 1, last)));
                }

                last = start;
            }
            else if (last - start == mergeFactor)
            {
                // mergeFactor eligible segments were found, add them as a merge.
                spec.Add(new MergePolicy.OneMerge(segments.SubList(start, last)));
                last = start;
            }

            --start;
        }

        // Add any left-over segments, unless there is just 1
        // already fully merged
        if (last > 0 && (++start + 1 < last || !IsMerged(infos, infos.Info(start), mergeContext)))
        {
            spec.Add(new MergePolicy.OneMerge(segments.SubList(start, last)));
        }

        return spec.merges.Count == 0 ? null : spec;
    }

    /// <summary>
    /// Returns the merges necessary to forceMerge the index. This method constraints the returned
    /// merges only by the <c>maxNumSegments</c> parameter, and guaranteed that exactly that number of
    /// segments will remain in the index.
    /// </summary>
    private MergePolicy.MergeSpecification FindForcedMergesMaxNumSegments(SegmentInfos infos, int maxNumSegments, int last, IMergeContext mergeContext)
    {
        MergePolicy.MergeSpecification spec = new MergePolicy.MergeSpecification();
        IList<SegmentCommitInfo> segments = infos.AsList();
        // First, enroll all "full" merges (size
        // mergeFactor) to potentially be run concurrently:
        while (last - maxNumSegments + 1 >= mergeFactor)
        {
            spec.Add(new MergePolicy.OneMerge(segments.SubList(last - mergeFactor, last)));
            last -= mergeFactor;
        }

        // Only if there are no full merges pending do we
        // add a final partial (< mergeFactor segments) merge:
        if (0 == spec.merges.Count)
        {
            if (maxNumSegments == 1)
            {
                // Since we must merge down to 1 segment, the
                // choice is simple:
                if (last > 1 || !IsMerged(infos, infos.Info(0), mergeContext))
                {
                    spec.Add(new MergePolicy.OneMerge(segments.SubList(0, last)));
                }
            }
            else if (last > maxNumSegments)
            {
                // Take care to pick a partial merge that is
                // least cost, but does not make the index too
                // lopsided.  If we always just picked the
                // partial tail then we could produce a highly
                // lopsided index over time:
                // We must merge this many segments to leave
                // maxNumSegments in the index (from when
                // forceMerge was first kicked off):
                int finalMergeSize = last - maxNumSegments + 1;
                // Consider all possible starting points:
                long bestSize = 0;
                int bestStart = 0;
                for (int i = 0; i < last - finalMergeSize + 1; i++)
                {
                    long sumSize = 0;
                    for (int j = 0; j < finalMergeSize; j++)
                    {
                        sumSize += Size(infos.Info(j + i), mergeContext);
                    }

                    if (i == 0 || (sumSize < 2 * Size(infos.Info(i - 1), mergeContext) && sumSize < bestSize))
                    {
                        bestStart = i;
                        bestSize = sumSize;
                    }
                }

                spec.Add(new MergePolicy.OneMerge(segments.SubList(bestStart, bestStart + finalMergeSize)));
            }
        }

        return spec.merges.Count == 0 ? null : spec;
    }

    /// <summary>
    /// Returns the merges necessary to merge the index down to a specified number of segments. This
    /// respects the <c>MaxMergeSizeForForcedMerge</c> setting. By default, and assuming <c>maxNumSegments=1</c>, only one segment will be left in the index, where that segment has no
    /// deletions pending nor separate norms, and it is in compound file format if the current
    /// useCompoundFile setting is true. This method returns multiple merges (mergeFactor at a time) so
    /// the <see cref="MergeScheduler"/> in use may make use of concurrency.
    /// </summary>
    public override MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos infos, int maxNumSegments, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, IMergeContext mergeContext)
    {
        if (Asserts.Enabled && !(maxNumSegments > 0))
            throw new InvalidOperationException("maxNumSegments>0");
        if (Verbose(mergeContext))
        {
            Message("findForcedMerges: maxNumSegs=" + maxNumSegments + " segsToMerge=" + JavaText.Format(segmentsToMerge), mergeContext);
        }

        // If the segments are already merged (e.g. there's only 1 segment), or
        // there are <maxNumSegments:.
        if (IsMerged(infos, maxNumSegments, segmentsToMerge, mergeContext))
        {
            if (Verbose(mergeContext))
            {
                Message("already merged; skip", mergeContext);
            }

            return null;
        }

        // Find the newest (rightmost) segment that needs to
        // be merged (other segments may have been flushed
        // since merging started):
        int last = infos.Count();
        while (last > 0)
        {
            SegmentCommitInfo info = infos.Info(--last);
            if (segmentsToMerge.GetValueOrDefaultNullable(info, null) != null)
            {
                last++;
                break;
            }
        }

        if (last == 0)
        {
            if (Verbose(mergeContext))
            {
                Message("last == 0; skip", mergeContext);
            }

            return null;
        }

        // There is only one segment already, and it is merged
        if (maxNumSegments == 1 && last == 1 && IsMerged(infos, infos.Info(0), mergeContext))
        {
            if (Verbose(mergeContext))
            {
                Message("already 1 seg; skip", mergeContext);
            }

            return null;
        }

        // Check if there are any segments above the threshold
        bool anyTooLarge = false;
        for (int i = 0; i < last; i++)
        {
            SegmentCommitInfo info = infos.Info(i);
            if (Size(info, mergeContext) > maxMergeSizeForForcedMerge || SizeDocs(info, mergeContext) > maxMergeDocs)
            {
                anyTooLarge = true;
                break;
            }
        }

        if (anyTooLarge)
        {
            return FindForcedMergesSizeLimit(infos, last, mergeContext);
        }
        else
        {
            return FindForcedMergesMaxNumSegments(infos, maxNumSegments, last, mergeContext);
        }
    }

    /// <summary>
    /// Finds merges necessary to force-merge all deletes from the index. Adjacent segments with
    /// deletes are grouped up to <see cref="SetMergeFactor">mergeFactor</see>, <c>maxMergeSize</c>, and <see cref="SetMaxMergeDocs">maxMergeDocs</see>; a single oversized segment is merged alone.
    /// </summary>
    public override MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, IMergeContext mergeContext)
    {
        IList<SegmentCommitInfo> segments = segmentInfos.AsList();
        int numSegments = segments.Count;
        if (Verbose(mergeContext))
        {
            Message("findForcedDeleteMerges: " + numSegments + " segments", mergeContext);
        }

        MergePolicy.MergeSpecification spec = new MergePolicy.MergeSpecification();
        int firstSegmentWithDeletions = -1;
        long mergeSize = 0;
        long mergeDocs = 0;
        if (Asserts.Enabled && !(mergeContext != null))
            throw new InvalidOperationException("mergeContext!=null");
        for (int i = 0; i < numSegments; i++)
        {
            SegmentCommitInfo info = segmentInfos.Info(i);
            int delCount = mergeContext.NumDeletesToMerge(info);
            if (Asserts.Enabled && !AssertDelCount(delCount, info))
                throw new InvalidOperationException("AssertDelCount(delCount,info)");
            if (delCount > 0)
            {
                if (Verbose(mergeContext))
                {
                    Message("  segment " + info.info.name + " has deletions", mergeContext);
                }

                long segmentSize = Size(info, mergeContext);
                long segmentDocs = SizeDocs(info, mergeContext);
                // Subtract to avoid long overflow when maxMergeSize == Long.MAX_VALUE.
                if (firstSegmentWithDeletions != -1 && (i - firstSegmentWithDeletions == mergeFactor || segmentSize > maxMergeSize - mergeSize || segmentDocs > maxMergeDocs - mergeDocs))
                {
                    if (Verbose(mergeContext))
                    {
                        Message("  add merge " + firstSegmentWithDeletions + " to " + (i - 1) + " inclusive", mergeContext);
                    }

                    spec.Add(new MergePolicy.OneMerge(segments.SubList(firstSegmentWithDeletions, i)));
                    firstSegmentWithDeletions = -1;
                    mergeSize = 0;
                    mergeDocs = 0;
                }

                if (firstSegmentWithDeletions == -1)
                {
                    firstSegmentWithDeletions = i;
                    mergeSize = segmentSize;
                    mergeDocs = segmentDocs;
                }
                else
                {
                    mergeSize += segmentSize;
                    mergeDocs += segmentDocs;
                }
            }
            else if (firstSegmentWithDeletions != -1)
            {
                // End of a sequence of segments with deletions, so,
                // merge those past segments even if it's fewer than
                // mergeFactor segments
                if (Verbose(mergeContext))
                {
                    Message("  add merge " + firstSegmentWithDeletions + " to " + (i - 1) + " inclusive", mergeContext);
                }

                spec.Add(new MergePolicy.OneMerge(segments.SubList(firstSegmentWithDeletions, i)));
                firstSegmentWithDeletions = -1;
                mergeSize = 0;
                mergeDocs = 0;
            }
        }

        if (firstSegmentWithDeletions != -1)
        {
            if (Verbose(mergeContext))
            {
                Message("  add merge " + firstSegmentWithDeletions + " to " + (numSegments - 1) + " inclusive", mergeContext);
            }

            spec.Add(new MergePolicy.OneMerge(segments.SubList(firstSegmentWithDeletions, numSegments)));
        }

        return spec;
    }

    private record SegmentInfoAndLevel(SegmentCommitInfo info, float level) : IComparable<SegmentInfoAndLevel>
    {
        // Sorts largest to smallest
        public virtual int CompareTo(SegmentInfoAndLevel other)
        {
            return FloatUtils.Compare(other.level, level);
        }
    }

    /// <summary>
    /// Checks if any merges are now necessary and returns a <see cref="Lucene.Index.MergePolicy.MergeSpecification"/> if
    /// so. A merge is necessary when there are more than <see cref="SetMergeFactor"/> segments at a given
    /// level. When multiple levels have too many segments, this method will return multiple merges,
    /// allowing the <see cref="MergeScheduler"/> to use concurrency.
    /// </summary>
    public override MergePolicy.MergeSpecification FindMerges(MergeTrigger? mergeTrigger, SegmentInfos infos, IMergeContext mergeContext)
    {
        int numSegments = infos.Count();
        if (Verbose(mergeContext))
        {
            Message("findMerges: " + numSegments + " segments", mergeContext);
        }

        // Compute levels, which is just log (base mergeFactor)
        // of the size of each segment
        IList<SegmentInfoAndLevel> levels = new List<SegmentInfoAndLevel>(numSegments);
        float norm = (float)Math.Log(mergeFactor);
        ISet<SegmentCommitInfo> mergingSegments = mergeContext.GetMergingSegments();
        int totalDocCount = 0;
        for (int i = 0; i < numSegments; i++)
        {
            SegmentCommitInfo info = infos.Info(i);
            totalDocCount += (int)SizeDocs(info, mergeContext);
            long size = Size(info, mergeContext);
            // Floor tiny segments
            if (size < 1)
            {
                size = 1;
            }

            SegmentInfoAndLevel infoLevel = new SegmentInfoAndLevel(info, (float)Math.Log((double)size) / norm);
            levels.Add(infoLevel);
            if (Verbose(mergeContext))
            {
                long segBytes = SizeBytes(info, mergeContext);
                string extra = mergingSegments.Contains(info) ? " [merging]" : "";
                if (size >= maxMergeSize)
                {
                    extra += " [skip: too large]";
                }

                Message("seg=" + SegString(mergeContext, Collections.Singleton(info)) + " level=" + infoLevel.level + " size=" + String.Format(Locale.ROOT, "{0:F3} MB", segBytes / 1024.0 / 1024.0) + extra, mergeContext);
            }
        }

        float levelFloor;
        if (minMergeSize <= 0)
            levelFloor = (float)0.0;
        else
            levelFloor = (float)(Math.Log((double)minMergeSize) / norm);
        MergePolicy.MergeSpecification spec = null;
        int numMergeableSegments = levels.Count;
        // precompute the max level on the right side.
        // arr size is numMergeableSegments + 1 to handle the case
        // when numMergeableSegments is 0.
        float[] maxLevels = new float[numMergeableSegments + 1];
        // -1 is definitely the minimum value, because Math.log(1) is 0.
        maxLevels[numMergeableSegments] = -1.0F;
        for (int i = numMergeableSegments - 1; i >= 0; i--)
        {
            maxLevels[i] = Math.Max(levels[i].level, maxLevels[i + 1]);
        }

        int start = 0;
        while (start < numMergeableSegments)
        {
            // Find max level of all segments not already
            // quantized.
            float maxLevel = maxLevels[start];
            // Now search backwards for the rightmost segment that
            // falls into this level:
            float levelBottom;
            if (maxLevel > levelFloor)
            {
                // With a merge factor of 10, this means that the biggest segment and the smallest segment
                // that take part of a merge have a size difference of at most 5.6x.
                levelBottom = (float)(maxLevel - LEVEL_LOG_SPAN);
            }
            else
            {
                // For segments below the floor size, we allow more unbalanced merges, but still somewhat
                // balanced to avoid running into O(n^2) merging.
                // With a merge factor of 10, this means that the biggest segment and the smallest segment
                // that take part of a merge have a size difference of at most 31.6x.
                levelBottom = (float)(maxLevel - 2 * LEVEL_LOG_SPAN);
            }

            int upto = numMergeableSegments - 1;
            while (upto >= start)
            {
                if (levels[upto].level >= levelBottom)
                {
                    break;
                }

                upto--;
            }

            if (Verbose(mergeContext))
            {
                Message("  level " + levelBottom + " to " + maxLevel + ": " + (1 + upto - start) + " segments", mergeContext);
            }

            int maxMergeDocs = Math.Min(this.maxMergeDocs, MathUtils.CeilDiv(totalDocCount, targetSearchConcurrency));
            // Finally, record all merges that are viable at this level:
            int end = start + mergeFactor;
            while (end <= 1 + upto)
            {
                bool anyMerging = false;
                long mergeSize = 0;
                long mergeDocs = 0;
                for (int i = start; i < end; i++)
                {
                    SegmentInfoAndLevel segLevel = levels[i];
                    SegmentCommitInfo info = segLevel.info;
                    if (mergingSegments.Contains(info))
                    {
                        anyMerging = true;
                        break;
                    }

                    long segmentSize = Size(info, mergeContext);
                    long segmentDocs = SizeDocs(info, mergeContext);
                    if (mergeSize + segmentSize > maxMergeSize || mergeDocs + segmentDocs > maxMergeDocs)
                    {
                        // This merge is full, stop adding more segments to it
                        if (i == start)
                        {
                            // This segment alone is too large, return a singleton merge
                            if (Verbose(mergeContext))
                            {
                                Message("    " + i + " is larger than the max merge size/docs; ignoring", mergeContext);
                            }

                            end = i + 1;
                        }
                        else
                        {
                            // Previous segments are under the max merge size, return them
                            end = i;
                        }

                        break;
                    }

                    mergeSize += segmentSize;
                    mergeDocs += segmentDocs;
                }

                if (end - start >= mergeFactor && minMergeSize < maxMergeSize && mergeSize < minMergeSize && anyMerging == false)
                {
                    // If the merge has mergeFactor segments but is still smaller than the min merged segment
                    // size, keep packing candidate segments.
                    while (end < 1 + upto)
                    {
                        SegmentInfoAndLevel segLevel = levels[end];
                        SegmentCommitInfo info = segLevel.info;
                        if (mergingSegments.Contains(info))
                        {
                            anyMerging = true;
                            break;
                        }

                        long segmentSize = Size(info, mergeContext);
                        long segmentDocs = SizeDocs(info, mergeContext);
                        if (mergeSize + segmentSize > minMergeSize || mergeDocs + segmentDocs > maxMergeDocs)
                        {
                            break;
                        }

                        mergeSize += segmentSize;
                        mergeDocs += segmentDocs;
                        end++;
                    }
                }

                if (anyMerging || end - start <= 1)
                {
                }
                else
                {
                    if (spec == null)
                    {
                        spec = new MergePolicy.MergeSpecification();
                    }

                    IList<SegmentCommitInfo> mergeInfos = new List<SegmentCommitInfo>(end - start);
                    for (int i = start; i < end; i++)
                    {
                        mergeInfos.Add(levels[i].info);
                        if (Asserts.Enabled && !infos.Contains(levels[i].info))
                            throw new InvalidOperationException("infos.Contains(levels[i].info)");
                    }

                    if (Verbose(mergeContext))
                    {
                        Message("  add merge=" + SegString(mergeContext, mergeInfos) + " start=" + start + " end=" + end, mergeContext);
                    }

                    spec.Add(new MergePolicy.OneMerge(mergeInfos));
                }

                start = end;
                end = start + mergeFactor;
            }

            start = 1 + upto;
        }

        return spec;
    }

    /// <summary>
    /// <para>
    /// Determines the largest segment (measured by document count) that may be merged with other
    /// segments. Small values (e.g., less than 10,000) are best for interactive indexing, as this
    /// limits the length of pauses while indexing to a few seconds. Larger values are best for batched
    /// indexing and speedier searches.
    /// </para>
    /// <para>
    /// The default value is <c>int.MAX_VALUE</c>.
    /// </para>
    /// <para>
    /// The default merge policy (<see cref="LogByteSizeMergePolicy"/>) also allows you to set this limit
    /// by net size (in MB) of the segment, using <see cref="LogByteSizeMergePolicy.SetMaxMergeMB"/>.
    /// </para>
    /// </summary>
    public virtual void SetMaxMergeDocs(int maxMergeDocs)
    {
        this.maxMergeDocs = maxMergeDocs;
    }

    /// <summary>
    /// Returns the largest segment (measured by document count) that may be merged with other
    /// segments.
    /// </summary>
    /// <seealso cref="SetMaxMergeDocs"/>
    public virtual int GetMaxMergeDocs()
    {
        return maxMergeDocs;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("[" + GetType().GetSimpleName() + ": ");
        sb.Append("minMergeSize=").Append(minMergeSize).Append(", ");
        sb.Append("mergeFactor=").Append(mergeFactor).Append(", ");
        sb.Append("maxMergeSize=").Append(maxMergeSize).Append(", ");
        sb.Append("maxMergeSizeForForcedMerge=").Append(maxMergeSizeForForcedMerge).Append(", ");
        sb.Append("calibrateSizeByDeletes=").Append(JavaText.Format(calibrateSizeByDeletes)).Append(", ");
        sb.Append("maxMergeDocs=").Append(maxMergeDocs).Append(", ");
        sb.Append("]");
        return sb.ToString();
    }
}
