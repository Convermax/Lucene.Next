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
public class LogByteSizeMergePolicy : LogMergePolicy
{
    /// <summary>
    /// Default minimum segment size. @see setMinMergeMB
    /// </summary>
    public static readonly double DEFAULT_MIN_MERGE_MB = 1.6;
    /// <summary>
    /// Default maximum segment size. A segment of this size or larger will never be merged. @see
    /// setMaxMergeMB
    /// </summary>
    public static readonly double DEFAULT_MAX_MERGE_MB = 2048;
    /// <summary>
    /// Default maximum segment size. A segment of this size or larger will never be merged during
    /// forceMerge. @see setMaxMergeMBForForceMerge
    /// </summary>
    public static readonly double DEFAULT_MAX_MERGE_MB_FOR_FORCED_MERGE = long.MaxValue;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public LogByteSizeMergePolicy()
    {
        minMergeSize = (long)((DEFAULT_MIN_MERGE_MB * 1024 * 1024));
        maxMergeSize = (long)((DEFAULT_MAX_MERGE_MB * 1024 * 1024));
        // NOTE: in Java, if you cast a too-large double to long, as we are doing here, then it becomes
        // long.MaxValue
        maxMergeSizeForForcedMerge = (long)((DEFAULT_MAX_MERGE_MB_FOR_FORCED_MERGE * 1024 * 1024));
    }

    protected override long Size(SegmentCommitInfo info, MergeContext mergeContext)
    {
        return SizeBytes(info, mergeContext);
    }

    /// <summary>
    /// Determines the largest segment (measured by total byte size of the segment's files, in MB) that
    /// may be merged with other segments. Small values (e.g., less than 50 MB) are best for
    /// interactive indexing, as this limits the length of pauses while indexing to a few seconds.
    /// Larger values are best for batched indexing and speedier searches.
    /// 
    /// <p>Note that {@link #setMaxMergeDocs} is also used to check whether a segment is too large for
    /// merging (it's either or).
    /// </summary>
    public virtual void SetMaxMergeMB(double mb)
    {
        maxMergeSize = (long)((mb * 1024 * 1024));
    }

    /// <summary>
    /// Returns the largest segment (measured by total byte size of the segment's files, in MB) that
    /// may be merged with other segments.
    /// </summary>
    /// <remarks>@see#setMaxMergeMB</remarks>
    public virtual double GetMaxMergeMB()
    {
        return ((double)(maxMergeSize)) / 1024 / 1024;
    }

    /// <summary>
    /// Determines the largest segment (measured by total byte size of the segment's files, in MB) that
    /// may be merged with other segments during forceMerge. Setting it low will leave the index with
    /// more than 1 segment, even if {@link IndexWriter#forceMerge} is called.
    /// </summary>
    public virtual void SetMaxMergeMBForForcedMerge(double mb)
    {
        maxMergeSizeForForcedMerge = (long)((mb * 1024 * 1024));
    }

    /// <summary>
    /// Returns the largest segment (measured by total byte size of the segment's files, in MB) that
    /// may be merged with other segments during forceMerge.
    /// </summary>
    /// <remarks>@see#setMaxMergeMBForForcedMerge</remarks>
    public virtual double GetMaxMergeMBForForcedMerge()
    {
        return ((double)(maxMergeSizeForForcedMerge)) / 1024 / 1024;
    }

    /// <summary>
    /// Sets the minimum size for the lowest level segments. Any segments below this size are
    /// candidates for full-flush merges and be merged more aggressively in order to avoid having a
    /// long tail of small segments. Large values of this parameter increase the merging cost during
    /// indexing if you flush small segments.
    /// </summary>
    public virtual void SetMinMergeMB(double mb)
    {
        minMergeSize = (long)((mb * 1024 * 1024));
    }

    /// <summary>
    /// Get the minimum size for a segment to remain un-merged.
    /// </summary>
    /// <remarks>@see#setMinMergeMB *</remarks>
    public virtual double GetMinMergeMB()
    {
        return ((double)(minMergeSize)) / 1024 / 1024;
    }
}