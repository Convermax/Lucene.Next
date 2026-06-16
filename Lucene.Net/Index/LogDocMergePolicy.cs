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
public class LogDocMergePolicy : LogMergePolicy
{
    /// <summary>
    /// Default minimum segment size. @see setMinMergeDocs
    /// </summary>
    public static readonly int DEFAULT_MIN_MERGE_DOCS = 1000;
    /// <summary>
    /// Sole constructor, setting all settings to their defaults.
    /// </summary>
    public LogDocMergePolicy()
    {
        minMergeSize = DEFAULT_MIN_MERGE_DOCS;
        // maxMergeSize(ForForcedMerge) are never used by LogDocMergePolicy; set
        // it to long.MaxValue to disable it
        maxMergeSize = long.MaxValue;
        maxMergeSizeForForcedMerge = long.MaxValue;
    }

    protected override long Size(SegmentCommitInfo info, MergeContext mergeContext)
    {
        return SizeDocs(info, mergeContext);
    }

    public override SizeUnit GetSizeUnit()
    {
        return SizeUnit.DOCS;
    }

    /// <summary>
    /// Sets the minimum size for the lowest level segments. Any segments below this size are
    /// candidates for full-flush merges and merged more aggressively in order to avoid having a long
    /// tail of small segments. Large values of this parameter increase the merging cost during
    /// indexing if you flush small segments.
    /// </summary>
    public virtual void SetMinMergeDocs(int minMergeDocs)
    {
        minMergeSize = minMergeDocs;
    }

    /// <summary>
    /// Get the minimum size for a segment to remain un-merged.
    /// </summary>
    /// <remarks>@see#setMinMergeDocs *</remarks>
    public virtual int GetMinMergeDocs()
    {
        return (int)(minMergeSize);
    }
}