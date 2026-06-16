using Lucene.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Util;
public class TestLiveDocs : LuceneTestCase
{
    public virtual void TestSparseLiveDocsBasic()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        sparseSet.Set(10);
        sparseSet.Set(50);
        sparseSet.Set(100);
        // WHEN
        SparseLiveDocs liveDocs = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        // THEN
        AssertEquals(3, liveDocs.DeletedCount());
        AssertFalse("Doc 10 should be deleted", liveDocs[10]);
        AssertFalse("Doc 50 should be deleted", liveDocs[50]);
        AssertFalse("Doc 100 should be deleted", liveDocs[100]);
        AssertTrue("Doc 11 should be live", liveDocs[11]);
        AssertTrue("Doc 51 should be live", liveDocs[51]);
    }

    public virtual void TestDenseLiveDocsBasic()
    {
        // GIVEN
        int maxDoc = 1000;
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        fixedSet.Clear(10);
        fixedSet.Clear(50);
        fixedSet.Clear(100);
        // WHEN
        DenseLiveDocs liveDocs = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // THEN
        AssertEquals(3, liveDocs.DeletedCount());
        AssertFalse("Doc 10 should be deleted", liveDocs[10]);
        AssertFalse("Doc 50 should be deleted", liveDocs[50]);
        AssertFalse("Doc 100 should be deleted", liveDocs[100]);
        AssertTrue("Doc 11 should be live", liveDocs[11]);
        AssertTrue("Doc 51 should be live", liveDocs[51]);
    }

    public virtual void TestSparseLiveDocsIterator()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        int[] deletedDocs = new[]
        {
            5,
            50,
            100,
            150,
            500,
            999
        };
        foreach (int doc in deletedDocs)
        {
            sparseSet.Set(doc);
        }

        SparseLiveDocs liveDocs = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator it = liveDocs.DeletedDocsIterator();
        IList<int> iteratedDocs = new List();
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            iteratedDocs.Add(doc);
        }

        // THEN
        AssertEquals("Iterator cost should match deleted count", deletedDocs.Length, it.Cost());
        AssertEquals("Should iterate exact number of deleted docs", deletedDocs.Length, iteratedDocs.Count);
        for (int i = 0; i < deletedDocs.Length; i++)
        {
            AssertEquals("Deleted doc mismatch at position " + i, deletedDocs[i], iteratedDocs[i].IntValue());
        }
    }

    public virtual void TestDenseLiveDocsIterator()
    {
        // GIVEN
        int maxDoc = 1000;
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        int[] deletedDocs = new[]
        {
            5,
            50,
            100,
            150,
            500,
            999
        };
        foreach (int doc in deletedDocs)
        {
            fixedSet.Clear(doc);
        }

        DenseLiveDocs liveDocs = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator it = liveDocs.DeletedDocsIterator();
        IList<int> iteratedDocs = new List();
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            iteratedDocs.Add(doc);
        }

        // THEN
        AssertEquals("Iterator cost should match deleted count", deletedDocs.Length, it.Cost());
        AssertEquals("Should iterate exact number of deleted docs", deletedDocs.Length, iteratedDocs.Count);
        for (int i = 0; i < deletedDocs.Length; i++)
        {
            AssertEquals("Deleted doc mismatch at position " + i, deletedDocs[i], iteratedDocs[i].IntValue());
        }
    }

    public virtual void TestSparseDenseEquivalence()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        int[] deletedDocs = new[]
        {
            1,
            10,
            50,
            100,
            200,
            500,
            750,
            999
        };
        foreach (int doc in deletedDocs)
        {
            sparseSet.Set(doc);
            fixedSet.Clear(doc);
        }

        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        DocIdSetIterator sparseIt = sparse.DeletedDocsIterator();
        DocIdSetIterator denseIt = dense.DeletedDocsIterator();
        // THEN
        AssertEquals("Deleted counts should match", sparse.DeletedCount(), dense.DeletedCount());
        AssertEquals("Lengths should match", sparse.Length(), dense.Length());
        for (int i = 0; i < maxDoc; i++)
        {
            AssertEquals("get(" + i + ") should match", sparse[i], dense[i]);
        }

        int sparseDoc, denseDoc;
        do
        {
            sparseDoc = sparseIt.NextDoc();
            denseDoc = denseIt.NextDoc();
            AssertEquals("Iterators should return same documents", sparseDoc, denseDoc);
        }
        while (sparseDoc != DocIdSetIterator.NO_MORE_DOCS);
    }

    public virtual void TestEmptyIterator()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator sparseIt = sparse.DeletedDocsIterator();
        DocIdSetIterator denseIt = dense.DeletedDocsIterator();
        // THEN
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, sparseIt.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, denseIt.NextDoc());
    }

    public virtual void TestIteratorAdvance()
    {
        // GIVEN
        int maxDoc = 1000;
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        for (int i = 10; i <= 50; i += 10)
        {
            fixedSet.Clear(i);
        }

        DenseLiveDocs liveDocs = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator it = liveDocs.DeletedDocsIterator();
        // THEN
        AssertEquals(20, it.Advance(15));
        AssertEquals(30, it.NextDoc());
        AssertEquals(50, it.Advance(45));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.Advance(1000));
    }

    public virtual void TestRandomDeletions()
    {
        // GIVEN
        int maxDoc = TestUtil.NextInt(Random(), 1000, 10000);
        double deleteRatio = Random().NextDouble() * 0.5;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        IList<int> expectedDeleted = new List();
        for (int i = 0; i < maxDoc; i++)
        {
            if (Random().NextDouble() < deleteRatio)
            {
                sparseSet.Set(i);
                fixedSet.Clear(i);
                expectedDeleted.Add(i);
            }
        }

        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        IList<int> sparseDeleted = CollectDocs(sparse.DeletedDocsIterator());
        IList<int> denseDeleted = CollectDocs(dense.DeletedDocsIterator());
        // THEN
        AssertEquals("Deleted counts should match expected", expectedDeleted.Count, sparse.DeletedCount());
        AssertEquals("Sparse and dense counts should match", sparse.DeletedCount(), dense.DeletedCount());
        for (int i = 0; i < maxDoc; i++)
        {
            bool expectedLive = !expectedDeleted.Contains(i);
            AssertEquals("Sparse get(" + i + ") mismatch", expectedLive, sparse[i]);
            AssertEquals("Dense get(" + i + ") mismatch", expectedLive, dense[i]);
        }

        AssertEquals("Sparse iterator should return all deleted docs", expectedDeleted, sparseDeleted);
        AssertEquals("Dense iterator should return all deleted docs", expectedDeleted, denseDeleted);
    }

    public virtual void TestMemoryUsage()
    {
        // GIVEN
        int maxDoc = 1000000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        for (int i = 0; i < maxDoc / 1000; i++)
        {
            sparseSet.Set(i * 1000);
            fixedSet.Clear(i * 1000);
        }

        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        long sparseBytes = sparse.RamBytesUsed();
        long denseBytes = dense.RamBytesUsed();
        // THEN
        AssertTrue("Sparse should use less memory than dense for 0.1% deletions (sparse=" + sparseBytes + ", dense=" + denseBytes + ", ratio=" + String.Format(Locale.ROOT, "%.2f%%", 100.0 * sparseBytes / denseBytes) + ")", sparseBytes < denseBytes);
        AssertTrue("Sparse should use significantly less memory (< 50%) for very sparse deletions (ratio=" + String.Format(Locale.ROOT, "%.2f%%", 100.0 * sparseBytes / denseBytes) + ")", sparseBytes < denseBytes / 2);
    }

    public virtual void TestWrappingExistingBitSets()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseDeleted = new SparseFixedBitSet(maxDoc);
        sparseDeleted.Set(10);
        sparseDeleted.Set(50);
        sparseDeleted.Set(100);
        FixedBitSet liveSet = new FixedBitSet(maxDoc);
        liveSet[0] = maxDoc;
        liveSet.Clear(10);
        liveSet.Clear(50);
        liveSet.Clear(100);
        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseDeleted, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(liveSet, maxDoc).Build();
        // THEN
        AssertEquals(3, sparse.DeletedCount());
        AssertFalse(sparse[10]);
        AssertFalse(sparse[50]);
        AssertTrue(sparse[11]);
        AssertEquals(3, dense.DeletedCount());
        AssertFalse(dense[10]);
        AssertFalse(dense[50]);
        AssertTrue(dense[11]);
    }

    public virtual void TestSparseLiveDocsLiveIterator()
    {
        // GIVEN
        int maxDoc = 100;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        int[] deletedDocs = new[]
        {
            5,
            10,
            50,
            99
        };
        foreach (int doc in deletedDocs)
        {
            sparseSet.Set(doc);
        }

        SparseLiveDocs liveDocs = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator it = liveDocs.LiveDocsIterator();
        IList<int> iteratedDocs = CollectDocs(it);
        // THEN
        AssertEquals("Iterator cost should match live count", maxDoc - deletedDocs.Length, it.Cost());
        AssertEquals("Should iterate exact number of live docs", maxDoc - deletedDocs.Length, iteratedDocs.Count);
        foreach (int deletedDoc in deletedDocs)
        {
            AssertFalse("Deleted doc " + deletedDoc + " should not be in live iterator", iteratedDocs.Contains(deletedDoc));
        }

        for (int i = 1; i < iteratedDocs.Count; i++)
        {
            AssertTrue("Docs should be in ascending order", iteratedDocs[i] > iteratedDocs[i - 1]);
        }
    }

    public virtual void TestDenseLiveDocsLiveIterator()
    {
        // GIVEN
        int maxDoc = 100;
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        int[] deletedDocs = new[]
        {
            5,
            10,
            50,
            99
        };
        foreach (int doc in deletedDocs)
        {
            fixedSet.Clear(doc);
        }

        DenseLiveDocs liveDocs = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator it = liveDocs.LiveDocsIterator();
        IList<int> iteratedDocs = CollectDocs(it);
        // THEN
        AssertEquals("Iterator cost should match live count", maxDoc - deletedDocs.Length, it.Cost());
        AssertEquals("Should iterate exact number of live docs", maxDoc - deletedDocs.Length, iteratedDocs.Count);
        foreach (int deletedDoc in deletedDocs)
        {
            AssertFalse("Deleted doc " + deletedDoc + " should not be in live iterator", iteratedDocs.Contains(deletedDoc));
        }

        for (int i = 1; i < iteratedDocs.Count; i++)
        {
            AssertTrue("Docs should be in ascending order", iteratedDocs[i] > iteratedDocs[i - 1]);
        }
    }

    public virtual void TestLiveIteratorEquivalence()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        int[] deletedDocs = new[]
        {
            1,
            10,
            50,
            100,
            200,
            500,
            750,
            999
        };
        foreach (int doc in deletedDocs)
        {
            sparseSet.Set(doc);
            fixedSet.Clear(doc);
        }

        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator sparseIt = sparse.LiveDocsIterator();
        DocIdSetIterator denseIt = dense.LiveDocsIterator();
        // THEN
        int sparseDoc, denseDoc;
        do
        {
            sparseDoc = sparseIt.NextDoc();
            denseDoc = denseIt.NextDoc();
            AssertEquals("Live iterators should return same documents", sparseDoc, denseDoc);
        }
        while (sparseDoc != DocIdSetIterator.NO_MORE_DOCS);
    }

    public virtual void TestLiveIteratorFullIteration()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator sparseIt = sparse.LiveDocsIterator();
        DocIdSetIterator denseIt = dense.LiveDocsIterator();
        IList<int> sparseDocs = CollectDocs(sparseIt);
        IList<int> denseDocs = CollectDocs(denseIt);
        // THEN
        AssertEquals("Sparse iterator should return all docs", maxDoc, sparseDocs.Count);
        AssertEquals("Dense iterator should return all docs", maxDoc, denseDocs.Count);
        for (int i = 0; i < maxDoc; i++)
        {
            AssertEquals("Sparse doc at position " + i, i, sparseDocs[i].IntValue());
            AssertEquals("Dense doc at position " + i, i, denseDocs[i].IntValue());
        }
    }

    public virtual void TestLiveIteratorAdvance()
    {
        // GIVEN
        int maxDoc = 1000;
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        for (int i = 10; i <= 50; i += 10)
        {
            fixedSet.Clear(i);
        }

        DenseLiveDocs liveDocs = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        // WHEN
        DocIdSetIterator it = liveDocs.LiveDocsIterator();
        // THEN
        AssertEquals(11, it.Advance(10));
        AssertEquals(12, it.NextDoc());
        AssertEquals(21, it.Advance(20));
        AssertEquals(500, it.Advance(500));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.Advance(1000));
    }

    public virtual void TestRandomDeletionsLiveIterator()
    {
        // GIVEN
        int maxDoc = TestUtil.NextInt(Random(), 1000, 10000);
        double deleteRatio = Random().NextDouble() * 0.5;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        IList<int> expectedLive = new List();
        for (int i = 0; i < maxDoc; i++)
        {
            if (Random().NextDouble() < deleteRatio)
            {
                sparseSet.Set(i);
                fixedSet.Clear(i);
            }
            else
            {
                expectedLive.Add(i);
            }
        }

        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        IList<int> sparseLive = CollectDocs(sparse.LiveDocsIterator());
        IList<int> denseLive = CollectDocs(dense.LiveDocsIterator());
        // THEN
        AssertEquals("Sparse live iterator should return all live docs", expectedLive, sparseLive);
        AssertEquals("Dense live iterator should return all live docs", expectedLive, denseLive);
    }

    private IList<int> CollectDocs(DocIdSetIterator it)
    {
        IList<int> docs = new List();
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            docs.Add(doc);
        }

        return docs;
    }

    public virtual void TestSingleDocumentSegment()
    {
        // GIVEN
        int maxDoc = 1;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        sparseSet.Set(0);
        fixedSet.Clear(0);
        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        IList<int> sparseDeleted = CollectDocs(sparse.DeletedDocsIterator());
        IList<int> denseDeleted = CollectDocs(dense.DeletedDocsIterator());
        IList<int> sparseLive = CollectDocs(sparse.LiveDocsIterator());
        IList<int> denseLive = CollectDocs(dense.LiveDocsIterator());
        // THEN
        AssertFalse("Doc 0 should be deleted", sparse[0]);
        AssertFalse("Doc 0 should be deleted", dense[0]);
        AssertEquals(1, sparse.DeletedCount());
        AssertEquals(1, dense.DeletedCount());
        AssertEquals(List.Of(0), sparseDeleted);
        AssertEquals(List.Of(0), denseDeleted);
        AssertEquals(0, sparseLive.Count);
        AssertEquals(0, denseLive.Count);
    }

    public virtual void TestAllDocumentsDeleted()
    {
        // GIVEN
        int maxDoc = 100;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        for (int i = 0; i < maxDoc; i++)
        {
            sparseSet.Set(i);
            fixedSet.Clear(i);
        }

        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        IList<int> sparseDeleted = CollectDocs(sparse.DeletedDocsIterator());
        IList<int> denseDeleted = CollectDocs(dense.DeletedDocsIterator());
        IList<int> sparseLive = CollectDocs(sparse.LiveDocsIterator());
        IList<int> denseLive = CollectDocs(dense.LiveDocsIterator());
        // THEN
        AssertEquals(maxDoc, sparse.DeletedCount());
        AssertEquals(maxDoc, dense.DeletedCount());
        for (int i = 0; i < maxDoc; i++)
        {
            AssertFalse("Doc " + i + " should be deleted", sparse[i]);
            AssertFalse("Doc " + i + " should be deleted", dense[i]);
        }

        AssertEquals(maxDoc, sparseDeleted.Count);
        AssertEquals(maxDoc, denseDeleted.Count);
        for (int i = 0; i < maxDoc; i++)
        {
            AssertEquals(i, sparseDeleted[i].IntValue());
            AssertEquals(i, denseDeleted[i].IntValue());
        }

        AssertEquals(0, sparseLive.Count);
        AssertEquals(0, denseLive.Count);
    }

    public virtual void TestLargeSegment()
    {
        // GIVEN
        int maxDoc = 10000000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        for (int i = 0; i < maxDoc; i += 1000)
        {
            sparseSet.Set(i);
            fixedSet.Clear(i);
        }

        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        DocIdSetIterator sparseIt = sparse.DeletedDocsIterator();
        long sparseBytes = sparse.RamBytesUsed();
        long denseBytes = dense.RamBytesUsed();
        // THEN
        AssertEquals(10000, sparse.DeletedCount());
        AssertEquals(10000, dense.DeletedCount());
        AssertEquals(0, sparseIt.NextDoc());
        sparseIt.Advance(maxDoc - 1000);
        AssertEquals(maxDoc - 1000, sparseIt.DocID());
        AssertTrue("Sparse should use less memory than dense for 0.1% deletions (sparse=" + sparseBytes + ", dense=" + denseBytes + ")", sparseBytes < denseBytes);
        AssertTrue("Sparse should use significantly less memory (<50%) for very sparse deletions (ratio=" + String.Format(Locale.ROOT, "%.2f%%", 100.0 * sparseBytes / denseBytes) + ")", sparseBytes < denseBytes / 2);
    }

    public virtual void TestFirstAndLastDocDeletion()
    {
        // GIVEN
        int maxDoc = 1000;
        SparseFixedBitSet sparseSet = new SparseFixedBitSet(maxDoc);
        FixedBitSet fixedSet = new FixedBitSet(maxDoc);
        fixedSet[0] = maxDoc;
        sparseSet.Set(0);
        sparseSet.Set(maxDoc - 1);
        fixedSet.Clear(0);
        fixedSet.Clear(maxDoc - 1);
        // WHEN
        SparseLiveDocs sparse = SparseLiveDocs.Builder(sparseSet, maxDoc).Build();
        DenseLiveDocs dense = DenseLiveDocs.Builder(fixedSet, maxDoc).Build();
        IList<int> sparseDeleted = CollectDocs(sparse.DeletedDocsIterator());
        IList<int> denseDeleted = CollectDocs(dense.DeletedDocsIterator());
        IList<int> sparseLive = CollectDocs(sparse.LiveDocsIterator());
        IList<int> denseLive = CollectDocs(dense.LiveDocsIterator());
        // THEN
        AssertFalse("First doc should be deleted", sparse[0]);
        AssertFalse("Last doc should be deleted", sparse[maxDoc - 1]);
        AssertFalse("First doc should be deleted", dense[0]);
        AssertFalse("Last doc should be deleted", dense[maxDoc - 1]);
        AssertEquals(2, sparseDeleted.Count);
        AssertEquals(2, denseDeleted.Count);
        AssertEquals(0, sparseDeleted[0].IntValue());
        AssertEquals(maxDoc - 1, sparseDeleted[1].IntValue());
        AssertEquals(maxDoc - 2, sparseLive.Count);
        AssertEquals(maxDoc - 2, denseLive.Count);
        AssertEquals(1, sparseLive[0].IntValue());
        AssertEquals(maxDoc - 2, sparseLive[sparseLive.Count - 1].IntValue());
    }
}