using Lucene.Codecs;
using Lucene.Document;
using Lucene.Store;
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

namespace Lucene.Index;
public class TemporalMergePolicy : MergePolicy
{
    private static readonly Logger log = Logger.GetLogger(typeof(TemporalMergePolicy).GetName());
    // Configuration parameters
    private string temporalField = "";
    // 1 hour default
    private long baseTimeSeconds = 3600;
    // Minimum segments to trigger merge within a window
    private int minThreshold = 4;
    // Use exponential window sizing
    private bool useExponentialBuckets = true;
    // Maximum window size (1 year)
    private long maxWindowSizeSeconds = TimeUnit.DAYS.ToSeconds(365);
    private long maxAgeSeconds = long.MaxValue; // Don't compact segments older than this (default: no limit)
    // Maximum segments to merge from a window at once
    private int maxThreshold = 8;
    private double compactionRatio = 1.2D; // Ratio between the total docs and biggest segment to trigger merge
    private double forceMergeDeletesPctAllowed = 10.0D;
    private Dictionary<SegmentCommitInfo, SegmentDateRange> segmentDateRangeOverrides;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public TemporalMergePolicy()
    {
    }

    /// <summary>
    /// Sets the name of the timestamp field used for temporal bucketing. This field must be indexed as
    /// a {@link LongPoint} and contain timestamp values in seconds, milliseconds, or microseconds
    /// (auto-detected based on value magnitude).
    /// 
    /// <p><b>This parameter is required</b> and must be set before the policy can schedule any merges.
    /// The merge policy will extract the minimum and maximum timestamps from each segment to determine
    /// which time window the segment belongs to.
    /// 
    /// <p>Default is empty (no temporal field configured, policy is inactive).
    /// </summary>
    public virtual TemporalMergePolicy SetTemporalField(string temporalField)
    {
        if (temporalField == null || temporalField.IsBlank())
        {
            throw new ArgumentException("temporalField cannot be blank");
        }

        this.temporalField = temporalField;
        return this;
    }

    /// <summary>
    /// Returns the current temporal field name.
    /// </summary>
    /// <remarks>@see#setTemporalField</remarks>
    public virtual string GetTemporalField()
    {
        return temporalField;
    }

    /// <summary>
    /// Sets the base time window size in seconds. This determines the size of the smallest (most
    /// recent) time buckets.
    /// 
    /// <p>By default, window sizes grow exponentially: {@code baseTime}, {@code baseTime *
    /// minThreshold}, {@code baseTime * minThreshold^2}, etc. If you call {@link
    /// #disableExponentialBuckets()}, all windows will have the same size equal to {@code baseTime}.
    /// 
    /// <p>Smaller values create finer-grained time windows, which can improve query performance for
    /// time-range queries but may result in more segments. Larger values reduce the number of time
    /// windows but may mix data from a wider time range in the same segment.
    /// 
    /// <p>Default is 3600 seconds (1 hour).
    /// </summary>
    public virtual TemporalMergePolicy SetBaseTimeInSeconds(long baseTimeInSeconds)
    {
        if (baseTimeInSeconds <= 0)
        {
            throw new ArgumentException("baseTimeSeconds must be positive");
        }

        this.baseTimeSeconds = baseTimeInSeconds;
        return this;
    }

    /// <summary>
    /// Returns the current base time window size in seconds.
    /// </summary>
    /// <remarks>@see#setBaseTimeInSeconds</remarks>
    public virtual long GetBaseTimeInSeconds()
    {
        return baseTimeSeconds;
    }

    /// <summary>
    /// Sets the minimum number of segments required in a time window to trigger a merge. Higher values
    /// reduce merge frequency and I/O but allow more segments to accumulate. Lower values keep segment
    /// counts lower but increase write amplification.
    /// 
    /// <p>This threshold is also used as the growth factor for exponential bucketing (which is enabled
    /// by default). For example, with {@code minThreshold=4}, window sizes will be: {@code baseTime},
    /// {@code baseTime * 4}, {@code baseTime * 16}, etc.
    /// 
    /// <p>Must be at least 2 and cannot exceed {@link #setMaxThreshold}. Default is 4.
    /// </summary>
    public virtual TemporalMergePolicy SetMinThreshold(int minThreshold)
    {
        if (minThreshold < 2)
        {
            throw new ArgumentException("minThreshold must be at least 2");
        }

        if (minThreshold > maxThreshold)
        {
            throw new ArgumentException("minThreshold cannot exceed maxThreshold (" + maxThreshold + ")");
        }

        this.minThreshold = minThreshold;
        return this;
    }

    /// <summary>
    /// Returns the current minimum threshold for merging.
    /// </summary>
    /// <remarks>@see#setMinThreshold</remarks>
    public virtual int GetMinThreshold()
    {
        return minThreshold;
    }

    /// <summary>
    /// Disables exponentially growing time windows. By default, older data is grouped into
    /// progressively larger time buckets: {@code baseTime}, {@code baseTime * minThreshold}, {@code
    /// baseTime * minThreshold^2}, etc.
    /// 
    /// <p>Calling this method changes the behavior so that all time windows have a fixed size equal to
    /// {@code baseTime}, which can be useful for workloads with uniform query patterns across all time
    /// ranges.
    /// 
    /// <p>Exponential bucketing (the default) is recommended for typical time-series use cases where
    /// recent data is accessed more frequently than older data.
    /// </summary>
    public virtual TemporalMergePolicy DisableExponentialBuckets()
    {
        this.useExponentialBuckets = false;
        return this;
    }

    /// <summary>
    /// Returns whether exponential bucketing is enabled.
    /// </summary>
    /// <remarks>@see#disableExponentialBuckets()</remarks>
    public virtual bool GetUseExponentialBuckets()
    {
        return useExponentialBuckets;
    }

    /// <summary>
    /// Sets the maximum number of segments to merge at once within a time window. Larger values allow
    /// more aggressive merging (reducing segment count faster) but increase the cost of individual
    /// merge operations.
    /// 
    /// <p>Must be at least equal to {@link #setMinThreshold}. When a time window accumulates more
    /// segments than this threshold, the policy will schedule multiple smaller merges rather than one
    /// large merge.
    /// 
    /// <p>Default is 8.
    /// </summary>
    public virtual TemporalMergePolicy SetMaxThreshold(int maxThreshold)
    {
        if (maxThreshold < minThreshold)
        {
            throw new ArgumentException("maxThreshold must be >= minThreshold (" + minThreshold + ")");
        }

        this.maxThreshold = maxThreshold;
        return this;
    }

    /// <summary>
    /// Returns the current maximum threshold for merging.
    /// </summary>
    /// <remarks>@see#setMaxThreshold</remarks>
    public virtual int GetMaxThreshold()
    {
        return maxThreshold;
    }

    /// <summary>
    /// Sets the compaction ratio that controls when merges are triggered based on segment size
    /// distribution. A merge is considered when the total document count of candidate segments exceeds
    /// {@code largestSegment * compactionRatio}.
    /// 
    /// <p>Lower values (e.g., 1.2) trigger merges more aggressively, even when segment sizes are
    /// relatively balanced. Higher values (e.g., 2.0 or higher) wait for more size imbalance before
    /// merging, allowing more segments to accumulate but reducing write amplification.
    /// 
    /// <p>Setting this to exactly 1.0 enables the most aggressive merging mode, where merges occur
    /// whenever the minimum threshold is met, regardless of segment size distribution.
    /// 
    /// <p>This parameter works together with {@link #setMinThreshold}: a time window must have both
    /// (1) at least {@code minThreshold} segments, and (2) satisfy the compaction ratio, before a
    /// merge is triggered.
    /// 
    /// <p>Default is 1.2.
    /// </summary>
    public virtual TemporalMergePolicy SetCompactionRatio(double compactionRatio)
    {
        if (compactionRatio < 1.0D)
        {
            throw new ArgumentException("compactionRatio must be >= 1.0");
        }

        this.compactionRatio = compactionRatio;
        return this;
    }

    /// <summary>
    /// Returns the current compaction ratio.
    /// </summary>
    /// <remarks>@see#setCompactionRatio</remarks>
    public virtual double GetCompactionRatio()
    {
        return compactionRatio;
    }

    /// <summary>
    /// Sets the maximum size for exponentially growing time windows. When exponential bucketing is
    /// enabled (the default), window sizes grow exponentially but are capped at this value.
    /// 
    /// <p>This prevents extremely large time windows for very old data, which could mix data from
    /// vastly different time periods. Once window size reaches this limit, all older data uses
    /// fixed-size windows of this duration.
    /// 
    /// <p>Default is 31536000 seconds (365 days).
    /// </summary>
    public virtual TemporalMergePolicy SetMaxWindowSizeSeconds(long maxWindowSizeSeconds)
    {
        if (maxWindowSizeSeconds <= 0)
        {
            throw new ArgumentException("maxWindowSizeSeconds must be positive");
        }

        this.maxWindowSizeSeconds = maxWindowSizeSeconds;
        return this;
    }

    /// <summary>
    /// Returns the current maximum window size in seconds.
    /// </summary>
    /// <remarks>@see#setMaxWindowSizeSeconds</remarks>
    public virtual long GetMaxWindowSizeSeconds()
    {
        return maxWindowSizeSeconds;
    }

    /// <summary>
    /// Sets the maximum age threshold for merging segments. Segments containing data older than this
    /// threshold (based on current time minus the segment's maximum timestamp) will not be merged.
    /// 
    /// <p>This is useful for preventing unnecessary I/O on cold, historical data that is rarely
    /// queried. These old segments are placed in a special "old data" bucket and skipped during merge
    /// selection.
    /// 
    /// <p>Default is {@link Long#MAX_VALUE} (no age limit, all segments are merge candidates).
    /// </summary>
    public virtual TemporalMergePolicy SetMaxAgeSeconds(long maxAgeSeconds)
    {
        if (maxAgeSeconds <= 0)
        {
            throw new ArgumentException("maxAgeSeconds must be positive");
        }

        this.maxAgeSeconds = maxAgeSeconds;
        return this;
    }

    /// <summary>
    /// Returns the current maximum age threshold in seconds.
    /// </summary>
    /// <remarks>@see#setMaxAgeSeconds</remarks>
    public virtual long GetMaxAgeSeconds()
    {
        return maxAgeSeconds;
    }

    /// <summary>
    /// When {@link IndexWriter#forceMergeDeletes()} is called, only merge segments whose delete
    /// percentage exceeds this threshold. Lower values merge more aggressively to reclaim space from
    /// deleted documents, but increase I/O and write amplification.
    /// 
    /// <p>The delete percentage is calculated as: {@code (deleted docs / total docs) * 100}.
    /// 
    /// <p>Default is 10.0 (merge segments with more than 10% deleted documents).
    /// </summary>
    public virtual TemporalMergePolicy SetForceMergeDeletesPctAllowed(double pct)
    {
        if (pct < 0D)
        {
            throw new ArgumentException("forceMergeDeletesPctAllowed must be >= 0");
        }

        this.forceMergeDeletesPctAllowed = pct;
        return this;
    }

    /// <summary>
    /// Returns the current force merge deletes percentage threshold.
    /// </summary>
    /// <remarks>@see#setForceMergeDeletesPctAllowed</remarks>
    public virtual double GetForceMergeDeletesPctAllowed()
    {
        return forceMergeDeletesPctAllowed;
    }

    // Visible for testing.
    internal virtual void SetSegmentDateRangeOverrides(Dictionary<SegmentCommitInfo, SegmentDateRange> overrides)
    {
        this.segmentDateRangeOverrides = overrides;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger? trigger, SegmentInfos segments, MergeContext context)
    {
        if (temporalField == null || temporalField.IsBlank() || segments.Count() == 0)
        {
            // No date field configured, nothing to do
            return null;
        }

        // Identify which segments are already being processed by the MergeScheduler, to avoid already
        // merging errors
        ISet<SegmentCommitInfo> alreadyMerging = context != null ? context.GetMergingSegments() : Collections.EmptySet<SegmentCommitInfo>();
        // Resolve date ranges for all segments (ideally this will be cached in the future)
        Dictionary<SegmentCommitInfo, SegmentDateRange> allRanges = ResolveSegmentDateRanges(segments);
        if (allRanges.IsEmpty())
        {
            return null;
        }

        // Group only segments that are NOT already merging into time windows
        SortedDictionary<long, IList<SegmentCommitInfo>> windowBuckets = new TreeMap<long, IList<SegmentCommitInfo>>();
        long now = DummySystem.CurrentTimeMillis();
        foreach (SegmentCommitInfo info in segments)
        {
            // Skip segments that are already being merged
            if (alreadyMerging.Contains(info))
            {
                continue;
            }

            SegmentDateRange range = allRanges.GetValueOrDefault(info);
            if (range != null)
            {
                AssignToBucket(windowBuckets, now, info, range);
            }
        }

        if (windowBuckets.IsEmpty())
        {
            return null;
        }

        // Find merge candidates within time windows (only considering available segments)
        return FindMergeCandidates(windowBuckets, allRanges);
    }
    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, IDictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
    {
        if (maxSegmentCount < 1)
        {
            throw new ArgumentException("maxSegmentCount must be >= 1");
        }

        Dictionary<SegmentCommitInfo, SegmentDateRange> segmentDateRanges = ResolveSegmentDateRanges(segmentInfos);
        if (segmentDateRanges.IsEmpty())
        {
            return null;
        }

        bool mergeAll = segmentsToMerge == null || segmentsToMerge.IsEmpty();
        ISet<SegmentCommitInfo> merging = mergeContext != null ? mergeContext.GetMergingSegments() : Collections.EmptySet<SegmentCommitInfo>();
        Dictionary<SegmentCommitInfo, SegmentDateRange> eligibleRanges = new Dictionary<SegmentCommitInfo, SegmentDateRange>();
        bool forceMergeRunning = false;
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            bool include = mergeAll || segmentsToMerge.ContainsKey(info);
            if (include)
            {
                if (merging.Contains(info))
                {
                    forceMergeRunning = true;
                    break;
                }

                SegmentDateRange range = segmentDateRanges.GetValueOrDefault(info);
                if (range != null)
                {
                    eligibleRanges.Put(info, range);
                }
            }
        }

        if (forceMergeRunning)
        {
            return null;
        }

        if (eligibleRanges.IsEmpty())
        {
            return null;
        }

        IDictionary<long, IList<SegmentCommitInfo>> windowBuckets = GroupSegmentsByTimeWindow(eligibleRanges);
        int windowCount = windowBuckets.Count;
        if (windowCount == 0)
        {
            return null;
        }

        // Calculate target segments per window based on maxSegmentCount
        // IMPORTANT: We NEVER merge across time buckets, even in forceMerge
        // If maxSegmentCount < windowCount, we'll end up with more segments than requested
        // Default: merge each window to 1 segment
        int segmentsPerWindow;
        Lucene.Index.MergePolicy.MergeSpecification spec = null;
        int eligibleWindows;
        // First pass: count all windows (all windows are eligible for forced merge)
        eligibleWindows = windowBuckets.Count;
        // Recalculate segmentsPerWindow based on eligible windows
        segmentsPerWindow = Math.Max(1, maxSegmentCount / eligibleWindows);
        // Cap at maxThreshold to ensure we still merge aggressively even with few windows
        // Without this cap, a single window with 27 segments and maxSegmentCount=32
        // would result in segmentsPerWindow=32, causing no merges to be scheduled
        segmentsPerWindow = Math.Min(segmentsPerWindow, maxThreshold);
        // Second pass: schedule merges for all windows
        foreach (KeyValuePair<long, IList<SegmentCommitInfo>> entry in windowBuckets.EntrySet())
        {
            long windowStart = entry.GetKey();
            IList<SegmentCommitInfo> bucketSegments = entry.GetValue();
            // Skip old data bucket (-1 sentinel) - don't merge very old data
            if (windowStart == -1)
            {
                continue;
            }

            if (bucketSegments.Count < 2)
            {
                continue;
            }

            Lucene.Index.MergePolicy.MergeSpecification bucketSpec = BuildForcedMerges(bucketSegments, segmentsPerWindow);
            if (bucketSpec == null)
            {
                continue;
            }

            if (spec == null)
            {
                spec = new Lucene.Index.MergePolicy.MergeSpecification();
            }

            foreach (Lucene.Index.MergePolicy.OneMerge merge in bucketSpec.merges)
            {
                spec.Add(merge);
            }
        }

        return spec;
    }

    public override Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
    {
        if (mergeContext == null)
        {
            return null;
        }

        Dictionary<SegmentCommitInfo, SegmentDateRange> segmentDateRanges = ResolveSegmentDateRanges(segmentInfos);
        if (segmentDateRanges.IsEmpty())
        {
            return null;
        }

        ISet<SegmentCommitInfo> merging = mergeContext.GetMergingSegments();
        Dictionary<SegmentCommitInfo, SegmentDateRange> candidateRanges = new Dictionary<SegmentCommitInfo, SegmentDateRange>();
        Dictionary<SegmentCommitInfo, double> deleteRatios = new Dictionary<SegmentCommitInfo, double>();
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            if (merging.Contains(info))
            {
                continue;
            }

            int delCount = mergeContext.NumDeletesToMerge(info);
            if (delCount <= 0)
            {
                continue;
            }

            int maxDoc = Math.Max(1, info.info.MaxDoc());
            double pctDeletes = (100.0D * delCount) / maxDoc;
            if (pctDeletes > forceMergeDeletesPctAllowed)
            {
                SegmentDateRange range = segmentDateRanges.GetValueOrDefault(info);
                if (range != null)
                {
                    candidateRanges.Put(info, range);
                    deleteRatios.Put(info, pctDeletes);
                }
            }
        }

        if (candidateRanges.IsEmpty())
        {
            return null;
        }

        IDictionary<long, IList<SegmentCommitInfo>> windowBuckets = GroupSegmentsByTimeWindow(candidateRanges);
        Lucene.Index.MergePolicy.MergeSpecification spec = null;
        foreach (KeyValuePair<long, IList<SegmentCommitInfo>> entry in windowBuckets.EntrySet())
        {
            IList<SegmentCommitInfo> bucketSegments = entry.GetValue();
            if (bucketSegments.Count < 2)
            {
                continue;
            }

            bucketSegments.Sort(WrapperUtils.Create<SegmentCommitInfo> ((a, b) => DoubleUtils.Compare(deleteRatios.GetOrDefault(b, 0.0D), deleteRatios.GetOrDefault(a, 0.0D))));
            Lucene.Index.MergePolicy.MergeSpecification bucketSpec = BuildSequentialMerges(bucketSegments);
            if (bucketSpec == null)
            {
                continue;
            }

            if (spec == null)
            {
                spec = new Lucene.Index.MergePolicy.MergeSpecification();
            }

            foreach (Lucene.Index.MergePolicy.OneMerge merge in bucketSpec.merges)
            {
                spec.Add(merge);
            }
        }

        return spec;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("[" + GetType().GetSimpleName() + ": ");
        sb.Append("temporalField=").Append(temporalField).Append(", ");
        sb.Append("baseTimeSeconds=").Append(baseTimeSeconds).Append(", ");
        sb.Append("minThreshold=").Append(minThreshold).Append(", ");
        sb.Append("maxThreshold=").Append(maxThreshold).Append(", ");
        sb.Append("useExponentialBuckets=").Append(JavaText.Format(useExponentialBuckets)).Append(", ");
        sb.Append("maxWindowSizeSeconds=").Append(maxWindowSizeSeconds).Append(", ");
        sb.Append("maxAgeSeconds=").Append(maxAgeSeconds).Append(", ");
        sb.Append("compactionRatio=").Append(JavaText.Format(compactionRatio)).Append(", ");
        sb.Append("forceMergeDeletesPctAllowed=").Append(JavaText.Format(forceMergeDeletesPctAllowed));
        sb.Append("]");
        return sb.ToString();
    }

    /// <summary>
    /// Extract min/max date ranges from all segments by reading point values directly from segment
    /// files.
    /// 
    /// <p>This method uses the Codec API to read segment files directly, which allows it to access
    /// both committed and uncommitted (newly flushed) segments. This is done on purpose instead of
    /// using DirectoryReader.open(), which only sees committed segments and would miss segments that
    /// have been flushed but not yet committed during indexing.
    /// 
    /// <p>The method handles both regular segment files and compound file format (.cfs) segments.
    /// </summary>
    /// <param name = "segments">the segment infos to extract date ranges from</param>
    /// <returns>a map from segment info to its date range (min/max timestamps in milliseconds)</returns>
    private Dictionary<SegmentCommitInfo, SegmentDateRange> ExtractSegmentDateRanges(SegmentInfos segments)
    {
        Dictionary<SegmentCommitInfo, SegmentDateRange> ranges = new Dictionary<SegmentCommitInfo, SegmentDateRange>();
        if (segments.Count() == 0)
        {
            return ranges;
        }

        foreach (SegmentCommitInfo segmentInfo in segments)
        {
            try
            {
                SegmentDateRange range = ExtractDateRangeFromSegment(segmentInfo);
                if (range != null)
                {
                    ranges.Put(segmentInfo, range);
                }
            }
            catch (System.IO.IOException e)
            {
                log.Warning("Failed to read point values from segment " + segmentInfo.info.name + ": " + e.GetMessage());
            }
        }

        return ranges;
    }

    /// <summary>
    /// Extract date range (min/max timestamps) from a single segment by reading point values.
    /// </summary>
    /// <param name = "segmentInfo">the segment to read from</param>
    /// <returns>the date range, or null if the temporal field is not present or has no values</returns>
    /// <exception cref = "IOException">if there's an error reading the segment</exception>
    private SegmentDateRange ExtractDateRangeFromSegment(SegmentCommitInfo segmentInfo)
    {
        Lucene.Index.SegmentInfo si = segmentInfo.info;
        // Track compound directory separately to ensure we never close si.dir
        Lucene.Store.Directory compoundDir = null;
        try
        {
            Lucene.Store.Directory readerDir = si.GetUseCompoundFile() ? (compoundDir = si.GetCodec().CompoundFormat().GetCompoundReader(si.dir, si)) : si.dir;
            FieldInfos fieldInfos = si.GetCodec().FieldInfosFormat().Read(readerDir, si, "", IOContext.READONCE);
            // Validate that the temporal field exists and is a point field
            FieldInfo fieldInfo = fieldInfos.FieldInfo(temporalField);
            if (fieldInfo == null)
            {
                return null;
            }

            if (fieldInfo.GetPointDimensionCount() == 0)
            {
                log.Warning("Segment " + si.name + ": temporal field '" + temporalField + "' is not indexed as a point field (found: " + fieldInfo + "). " + "Skipping this segment for date-tiered merging. This may occur with legacy segments " + "or after schema changes.");
                return null;
            }

            // Read point values using the codec
            PointsFormat pointsFormat = si.GetCodec().PointsFormat();
            using (PointsReader pointsReader = pointsFormat.FieldsReader(new SegmentReadState(readerDir, si, fieldInfos, IOContext.READONCE)))
            {
                PointValues pointValues = pointsReader.GetValues(temporalField);
                if (pointValues == null)
                {
                    return null;
                }

                byte[] minPackedValue = pointValues.GetMinPackedValue();
                byte[] maxPackedValue = pointValues.GetMaxPackedValue();
                if (minPackedValue == null || maxPackedValue == null)
                {
                    return null;
                }

                // Decode the packed values as longs, we have to make an assumption here
                // since we don't have the schema :/
                long minDate = LongPoint.DecodeDimension(minPackedValue, 0);
                long maxDate = LongPoint.DecodeDimension(maxPackedValue, 0);
                // Convert to milliseconds based on detected unit
                long divisor = GetTemporalFieldDivisor(maxDate);
                long minDateMillis, maxDateMillis;
                if (divisor < 0)
                {
                    long multiplier = -divisor;
                    minDateMillis = minDate * multiplier;
                    maxDateMillis = maxDate * multiplier;
                }
                else
                {
                    minDateMillis = minDate / divisor;
                    maxDateMillis = maxDate / divisor;
                }

                return new SegmentDateRange(minDateMillis, maxDateMillis);
            }
        }
        finally
        {
            // Close compound directory if we opened it (never close si.dir)
            if (compoundDir != null)
            {
                compoundDir.Dispose();
            }
        }
    }

    // Auto-detect the divisor to convert the temporal field's raw value to milliseconds.
    private long GetTemporalFieldDivisor(long maxValue)
    {
        if (maxValue > 100000000000000L)
        {
            // Values > 10^14 are microseconds
            return 1000;
        }
        else if (maxValue > 100000000000L)
        {
            // Values > 10^11 are milliseconds
            return 1;
        }
        else
        {
            // Values <= 10^11 are seconds
            return -1000;
        }
    }

    // Group segments into time windows based on their maximum date.
    private SortedDictionary<long, IList<SegmentCommitInfo>> GroupSegmentsByTimeWindow(Dictionary<SegmentCommitInfo, SegmentDateRange> segmentDateRanges)
    {
        // Map from window identifier (bucket start timestamp) to segments
        SortedDictionary<long, IList<SegmentCommitInfo>> buckets = new TreeMap<long, IList<SegmentCommitInfo>>();
        long now = DummySystem.CurrentTimeMillis();
        foreach (KeyValuePair<SegmentCommitInfo, SegmentDateRange> entry in segmentDateRanges.EntrySet())
        {
            SegmentCommitInfo segment = entry.GetKey();
            SegmentDateRange dateRange = entry.GetValue();
            AssignToBucket(buckets, now, segment, dateRange);
        }

        return buckets;
    }

    private void AssignToBucket(SortedDictionary<long, IList<SegmentCommitInfo>> buckets, long now, SegmentCommitInfo segment, SegmentDateRange dateRange)
    {
        long maxDateSeconds = dateRange.maxDate / 1000;
        long bucket = GetBucketForTimestamp(maxDateSeconds, now / 1000);
        buckets.ComputeIfAbsent(bucket, ((_) => new List<SegmentCommitInfo>())).Add(segment);
    }

    private long GetBucketForTimestamp(long timestampSeconds, long nowSeconds)
    {
        long ageSeconds = nowSeconds - timestampSeconds;
        if (ageSeconds < 0)
        {
            // Future timestamp, put in most recent bucket
            ageSeconds = 0;
        }

        // If data is older than maxAgeSeconds, put it all in one monster "old data" bucket
        // Use -1 as the sentinel value since bucket IDs are timestamps (always >= 0)
        if (ageSeconds > maxAgeSeconds)
        {
            return -1;
        }

        if (useExponentialBuckets == false)
        {
            return (timestampSeconds / baseTimeSeconds) * baseTimeSeconds;
        }

        // Determine bucket (0 = baseTime, 1 = baseTime*minThreshold, 2 = baseTime*minThreshold^2,...
        long bucketSizeSeconds = baseTimeSeconds;
        while (ageSeconds >= bucketSizeSeconds * minThreshold && bucketSizeSeconds < maxWindowSizeSeconds)
        {
            bucketSizeSeconds *= minThreshold;
        }

        if (bucketSizeSeconds > maxWindowSizeSeconds)
        {
            bucketSizeSeconds = maxWindowSizeSeconds;
        }

        return (timestampSeconds / bucketSizeSeconds) * bucketSizeSeconds;
    }

    /// <summary>
    /// Find merge candidates within time windows. Merges segments when a window has >= minThreshold
    /// segments. Skips windows that are older than maxAgeSeconds.
    /// </summary>
    internal virtual Lucene.Index.MergePolicy.MergeSpecification FindMergeCandidates(IDictionary<long, IList<SegmentCommitInfo>> buckets, Dictionary<SegmentCommitInfo, SegmentDateRange> segmentDateRanges)
    {
        Lucene.Index.MergePolicy.MergeSpecification spec = null;
        foreach (KeyValuePair<long, IList<SegmentCommitInfo>> entry in buckets.EntrySet())
        {
            long windowStart = entry.GetKey();
            IList<SegmentCommitInfo> segmentsInWindow = entry.GetValue();
            // Skip old data bucket (-1 sentinel) - don't merge very old data
            if (windowStart == -1)
            {
                continue;
            }

            if (segmentsInWindow.Count < minThreshold)
            {
                continue;
            }

            IList<IList<SegmentCommitInfo>> mergesForWindow = PlanWindowMerges(windowStart, segmentsInWindow, segmentDateRanges);
            if (mergesForWindow.IsEmpty())
            {
                continue;
            }

            if (spec == null)
            {
                spec = new Lucene.Index.MergePolicy.MergeSpecification();
            }

            foreach (IList<SegmentCommitInfo> mergeSegments in mergesForWindow)
            {
                Lucene.Index.MergePolicy.OneMerge merge = new Lucene.Index.MergePolicy.OneMerge(mergeSegments);
                spec.Add(merge);
            }
        }

        return spec;
    }

    /// <summary>
    /// Builds merges for a single window, enforcing the compaction ratio and thresholds. Segments are
    /// sorted by their newest timestamp to ensure we merge recent data first.
    /// </summary>
    private IList<IList<SegmentCommitInfo>> PlanWindowMerges(long windowStart, IList<SegmentCommitInfo> segmentsInWindow, Dictionary<SegmentCommitInfo, SegmentDateRange> segmentDateRanges)
    {
        IList<SegmentCommitInfo> ordered = new List<SegmentCommitInfo>(segmentsInWindow);
        ordered.Sort(Comparator.ComparingLong<SegmentCommitInfo>(((sci) => segmentDateRanges[sci].maxDate)).Reversed());
        IList<IList<SegmentCommitInfo>> planned = new List<IList<SegmentCommitInfo>>();
        int cursor = 0;
        while (ordered.Count - cursor >= minThreshold)
        {
            long totalDocs = 0;
            long largestDocs = 0;
            int end = cursor;
            bool emittedMerge = false;
            while (end < ordered.Count && end - cursor < maxThreshold)
            {
                SegmentCommitInfo candidate = ordered[end];
                long docCount = candidate.info.MaxDoc();
                totalDocs += docCount;
                largestDocs = Math.Max(largestDocs, docCount);
                end++;
                int candidateSize = end - cursor;
                if (candidateSize < minThreshold)
                {
                    continue;
                }

                bool reachedMax = candidateSize == maxThreshold;
                bool exhaustedSegments = end == ordered.Count;
                // In aggressive mode (ratio <= 1.0), merge when:
                // 1. We reach maxThreshold (preferred), OR
                // 2. We've exhausted all segments and have at least minThreshold
                if (compactionRatio <= 1.0D)
                {
                    if (reachedMax || exhaustedSegments)
                    {
                        planned.Add(new List<SegmentCommitInfo>(ordered.SubList(cursor, end)));
                        cursor = end;
                        emittedMerge = true;
                        break;
                    }
                }
                else
                {
                    // In normal mode, merge when ratio is satisfied OR we reach maxThreshold
                    bool ratioSatisfied = totalDocs >= Math.Ceiling(largestDocs * compactionRatio);
                    if (ratioSatisfied || reachedMax)
                    {
                        planned.Add(new List<SegmentCommitInfo>(ordered.SubList(cursor, end)));
                        cursor = end;
                        emittedMerge = true;
                        break;
                    }
                }
            }

            if (emittedMerge == false)
            {
                break;
            }
        }

        return planned;
    }

    private Lucene.Index.MergePolicy.MergeSpecification BuildForcedMerges(IList<SegmentCommitInfo> candidates, int maxSegmentCount)
    {
        if (candidates.Count < 2)
        {
            return null;
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = null;
        int remaining = candidates.Count;
        int offset = 0;
        while (remaining > maxSegmentCount && (candidates.Count - offset) >= 2)
        {
            int neededReduction = remaining - maxSegmentCount;
            int mergeInputs = Math.Min(maxThreshold, Math.Max(2, neededReduction + 1));
            mergeInputs = Math.Min(mergeInputs, candidates.Count - offset);
            IList<SegmentCommitInfo> batch = candidates.SubList(offset, offset + mergeInputs);
            if (spec == null)
            {
                spec = new Lucene.Index.MergePolicy.MergeSpecification();
            }

            spec.Add(new Lucene.Index.MergePolicy.OneMerge(new List<SegmentCommitInfo>(batch)));
            offset += mergeInputs;
            remaining -= (mergeInputs - 1);
        }

        return spec;
    }

    private Lucene.Index.MergePolicy.MergeSpecification BuildSequentialMerges(IList<SegmentCommitInfo> candidates)
    {
        if (candidates.Count < 2)
        {
            return null;
        }

        Lucene.Index.MergePolicy.MergeSpecification spec = null;
        IList<SegmentCommitInfo> batch = new List<SegmentCommitInfo>(maxThreshold);
        foreach (SegmentCommitInfo info in candidates)
        {
            batch.Add(info);
            if (batch.Count == maxThreshold)
            {
                if (spec == null)
                {
                    spec = new Lucene.Index.MergePolicy.MergeSpecification();
                }

                spec.Add(new Lucene.Index.MergePolicy.OneMerge(new List<SegmentCommitInfo>(batch)));
                batch.Clear();
            }
        }

        if (batch.Count > 1)
        {
            if (spec == null)
            {
                spec = new Lucene.Index.MergePolicy.MergeSpecification();
            }

            spec.Add(new Lucene.Index.MergePolicy.OneMerge(new List<SegmentCommitInfo>(batch)));
        }

        return spec;
    }

    private Dictionary<SegmentCommitInfo, SegmentDateRange> ResolveSegmentDateRanges(SegmentInfos segments)
    {
        if (segmentDateRangeOverrides != null)
        {
            return segmentDateRangeOverrides;
        }

        return ExtractSegmentDateRanges(segments);
    }

    /// <summary>
    /// Helper class to store min/max date range for a segment.
    /// </summary>
    public record SegmentDateRange(long minDate, long maxDate)
    {
    }
}
