using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestCachingMergeContext : LuceneTestCase
{
    public virtual void TestNumDeletesToMerge()
    {
        MockMergeContext mergeContext = new MockMergeContext();
        CachingMergeContext cachingMergeContext = new CachingMergeContext(mergeContext);
        AssertEquals(cachingMergeContext.NumDeletesToMerge(null), 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.Count, 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.GetOrDefault(null, -1), Integer.ValueOf(1));
        AssertEquals(mergeContext.count, 1);
        // increase the mock count
        mergeContext.NumDeletesToMerge(null);
        AssertEquals(mergeContext.count, 2);
        // assert the cache result still one
        AssertEquals(cachingMergeContext.NumDeletesToMerge(null), 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.Count, 1);
        AssertEquals(cachingMergeContext.cachedNumDeletesToMerge.GetOrDefault(null, -1), Integer.ValueOf(1));
    }

    private sealed class MockMergeContext : MergePolicy.MergeContext
    {
        internal int count = 0;
        public int NumDeletesToMerge(SegmentCommitInfo info)
        {
            this.count += 1;
            return this.count;
        }

        public int NumDeletedDocs(SegmentCommitInfo info)
        {
            return 0;
        }

        public InfoStream GetInfoStream()
        {
            return null;
        }

        public HashSet<SegmentCommitInfo> GetMergingSegments()
        {
            return null;
        }
    }
}