using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Search.Knn;
public class TestMultiLeafKnnCollector : LuceneTestCase
{
    /// <summary>
    /// Validates a fix for GH#13462
    /// </summary>
    public virtual void TestGlobalScoreCoordination()
    {
        int k = 7;
        BlockingFloatHeap globalHeap = new BlockingFloatHeap(k);
        MultiLeafKnnCollector collector1 = new MultiLeafKnnCollector(k, globalHeap, new TopKnnCollector(k, int.MaxValue));
        MultiLeafKnnCollector collector2 = new MultiLeafKnnCollector(k, globalHeap, new TopKnnCollector(k, int.MaxValue));
        // Collect k (7) hits in collector1 with scores [100, 106]:
        for (int i = 0; i < k; i++)
        {
            collector1.Collect(0, 100F + i);
        }

        // The global heap should be updated since k hits were collected, and have a min score of
        // 100:
        AssertEquals(100F, globalHeap.Peek(), 0F);
        AssertEquals(100F, collector1.MinCompetitiveSimilarity(), 0F);
        // Collect k (7) hits in collector2 with only two that are competitive (200 and 300),
        // which also forces an update of the global heap with collector2's hits. This is a tricky
        // case where the heap will not be fully ordered, so it ensures global queue updates don't
        // incorrectly short-circuit (see GH#13462):
        collector2.Collect(0, 10F);
        collector2.Collect(0, 11F);
        collector2.Collect(0, 12F);
        collector2.Collect(0, 13F);
        collector2.Collect(0, 200F);
        collector2.Collect(0, 14F);
        collector2.Collect(0, 300F);
        // At this point, our global heap should contain [102, 103, 104, 105, 106, 200, 300] since
        // values 200 and 300 from collector2 should have pushed out 100 and 101 from collector1.
        // The min value on the global heap should be 102:
        AssertEquals(102F, globalHeap.Peek(), 0F);
        AssertEquals(102F, collector2.MinCompetitiveSimilarity(), 0F);
    }
}