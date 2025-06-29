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

namespace Lucene.Index;
internal class CachingMergeContext : MergePolicy.MergeContext
{
    internal readonly MergePolicy.MergeContext mergeContext;
    internal readonly Dictionary<SegmentCommitInfo, int> cachedNumDeletesToMerge = new Dictionary<SegmentCommitInfo, int>();
    internal CachingMergeContext(MergePolicy.MergeContext mergeContext)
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