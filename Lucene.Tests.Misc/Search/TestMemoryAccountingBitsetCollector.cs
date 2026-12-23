using Lucene.Document;
using Lucene.Index;
using Lucene.Misc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Misc.Search;
public class TestMemoryAccountingBitsetCollector : LuceneTestCase
{
    internal Lucene.Store.Directory dir;
    internal IndexReader reader;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 1000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.NO));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.NO));
            doc.Add(new SortedDocValuesField("field2", new BytesRef(Convert.ToString(i % 2 == 0))));
            iw.AddDocument(doc);
        }

        reader = iw.GetReader();
        iw.Dispose();
    }


    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMemoryAccountingBitsetCollectorMemoryLimit()
    {
        long collectorMemoryLimit = 150;
        CollectorMemoryTracker tracker = new CollectorMemoryTracker("testMemoryTracker", collectorMemoryLimit);
        MemoryAccountingBitsetCollectorManager bitsetCollectorManager = new MemoryAccountingBitsetCollectorManager(tracker);
        IndexSearcher searcher = NewSearcher(reader);
        ExpectThrows(typeof(InvalidOperationException), (() => searcher.Search(MatchAllDocsQuery.INSTANCE, bitsetCollectorManager)));
    }

    public virtual void TestCollectedResult()
    {
        CollectorMemoryTracker tracker = new CollectorMemoryTracker("testMemoryTracker", long.MaxValue);
        MemoryAccountingBitsetCollectorManager bitsetCollectorManager = new MemoryAccountingBitsetCollectorManager(tracker);
        IndexSearcher searcher = NewSearcher(reader);
        MemoryAccountingBitsetCollectorManager.Result result = searcher.Search(MatchAllDocsQuery.INSTANCE, bitsetCollectorManager);
        AssertEquals(1000, result.bitSet.Cardinality());
        for (int i = 0; i < 1000; i++)
        {
            AssertTrue(result.bitSet[i]);
        }

        // For collector with collecting only 1 doc, 80 bytes are required.
        AssertTrue(result.totalBytesUsed >= 80);
    }

    public virtual void TestResultBitSetSizedToHighestMatchedDoc()
    {
        // Highly selective query: matches a single document early in the index. The result bitset
        // must be sized tightly to (highestMatchedDoc + 1) rather than padded to the last visited
        // leaf's docBase + maxDoc. Uses NewSearcher() to get randomized executor/slicing coverage;
        // the deterministic intra-segment case is exercised by the sister test below.
        CollectorMemoryTracker tracker = new CollectorMemoryTracker("testMemoryTracker", long.MaxValue);
        MemoryAccountingBitsetCollectorManager bitsetCollectorManager = new MemoryAccountingBitsetCollectorManager(tracker);
        IndexSearcher searcher = NewSearcher(reader);
        MemoryAccountingBitsetCollectorManager.Result result = searcher.Search(new TermQuery(new Term("field", "5")), bitsetCollectorManager);
        AssertEquals(1, result.bitSet.Cardinality());
        int matchedDoc = result.bitSet.NextSetBit(0);
        AssertEquals(matchedDoc + 1, result.bitSet.Length());
        AssertTrue(result.bitSet.Length() < reader.MaxDoc());
    }

    public virtual void TestResultBitSetSizedToHighestMatchedDocUnderIntraSegmentConcurrency()
    {
        CollectorMemoryTracker tracker = new CollectorMemoryTracker("testMemoryTracker", long.MaxValue);
        MemoryAccountingBitsetCollectorManager bitsetCollectorManager = new MemoryAccountingBitsetCollectorManager(tracker);
        IndexSearcher searcher = new AnonymousIndexSearcher(reader, WrapperUtils.Create((runnable) => runnable()));
        // Use a mid-index match so any given leaf's slice split lands the match in a non-trivial
        // partition, and the highest-set bit differs from the other tests.
        MemoryAccountingBitsetCollectorManager.Result result = searcher.Search(new TermQuery(new Term("field", "500")), bitsetCollectorManager);
        AssertEquals(1, result.bitSet.Cardinality());
        int matchedDoc = result.bitSet.NextSetBit(0);
        AssertEquals(matchedDoc + 1, result.bitSet.Length());
        AssertTrue(result.bitSet.Length() < reader.MaxDoc());
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public AnonymousIndexSearcher(IndexReader r, Executor executor) : base(r, executor)
        {
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            // Split each leaf into two partitions, each in its own slice, to force
            // intra-segment concurrency.
            IList<LeafSlice> slices = new List<LeafSlice>();
            foreach (LeafReaderContext ctx in leaves)
            {
                int maxDoc = ctx.Reader().MaxDoc();
                if (maxDoc <= 1)
                {
                    slices.Add(new LeafSlice(Collections.SingletonList(LeafReaderContextPartition.CreateForEntireSegment(ctx))));
                }
                else
                {
                    int mid = maxDoc / 2;
                    slices.Add(new LeafSlice(Collections.SingletonList(LeafReaderContextPartition.CreateFromAndTo(ctx, 0, mid))));
                    slices.Add(new LeafSlice(Collections.SingletonList(LeafReaderContextPartition.CreateFromAndTo(ctx, mid, maxDoc))));
                }
            }
            return slices.ToArray();
        }
    }

    public virtual void TestResultBitSetEmptyOnNoMatches()
    {
        CollectorMemoryTracker tracker = new CollectorMemoryTracker("testMemoryTracker", long.MaxValue);
        MemoryAccountingBitsetCollectorManager bitsetCollectorManager = new MemoryAccountingBitsetCollectorManager(tracker);
        IndexSearcher searcher = NewSearcher(reader);
        MemoryAccountingBitsetCollectorManager.Result result = searcher.Search(new TermQuery(new Term("field", "does-not-exist")), bitsetCollectorManager);
        AssertEquals(0, result.bitSet.Cardinality());
        // The bitset must have at least one bit so that the natural iteration idiom stays safe on
        // empty results: without this guard, NextSetBit(0) would read past an empty long[] and throw
        // IndexOutOfRangeException (see #16452 review).
        AssertEquals(1, result.bitSet.Length());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, result.bitSet.NextSetBit(0));
        AssertFalse(result.bitSet[0]);
    }
}