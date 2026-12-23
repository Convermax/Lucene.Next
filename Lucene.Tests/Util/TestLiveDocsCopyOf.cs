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
/// <summary>
/// Tests for {@link FixedBitSet#copyOf(Bits)} on {@link LiveDocs} implementations.
/// </summary>
public class TestLiveDocsCopyOf : LuceneTestCase
{
    public virtual void TestDenseLiveDocsCopyOf()
    {
        int maxDoc = AtLeast(1000);
        FixedBitSet liveBits = new FixedBitSet(maxDoc);
        liveBits.Set(0, maxDoc);
        // Delete some known positions
        liveBits.Clear(0);
        liveBits.Clear(42);
        liveBits.Clear(maxDoc - 1);

        DenseLiveDocs dense = DenseLiveDocs.Builder(liveBits, maxDoc).Build();
        FixedBitSet copy = FixedBitSet.CopyOf(dense);

        AssertEquals(maxDoc, copy.Length());
        for (int i = 0; i < maxDoc; i++)
        {
            AssertEquals("mismatch at doc " + i, dense.Get(i), copy.Get(i));
        }

        // PendingDeletes mutates the copy and publishes it, so it must not share state with the source
        copy.Clear(100);
        AssertTrue(dense.Get(100));
    }

    public virtual void TestSparseLiveDocsCopyOf()
    {
        int maxDoc = AtLeast(1000);
        SparseFixedBitSet deletedDocs = new SparseFixedBitSet(maxDoc);
        deletedDocs.Set(0);
        deletedDocs.Set(42);
        deletedDocs.Set(maxDoc - 1);

        SparseLiveDocs sparse = SparseLiveDocs.Builder(deletedDocs, maxDoc).Build();
        FixedBitSet copy = FixedBitSet.CopyOf(sparse);

        AssertEquals(maxDoc, copy.Length());
        for (int i = 0; i < maxDoc; i++)
        {
            AssertEquals("mismatch at doc " + i, sparse.Get(i), copy.Get(i));
        }

        copy.Clear(100);
        AssertTrue(sparse.Get(100));
    }

    public virtual void TestBoundarySizes()
    {
        // Word (64) and SparseFixedBitSet block (4096) boundaries
        foreach (int maxDoc in new int[] { 1, 63, 64, 65, 4095, 4096, 4097 })
        {
            int[] allDocs = new int[maxDoc];
            for (int i = 0; i < maxDoc; i++)
            {
                allDocs[i] = i;
            }

            AssertCopyOf(maxDoc, allDocs);
            AssertCopyOf(maxDoc, new int[] { Random().NextInt(maxDoc) });
            AssertCopyOf(maxDoc, new int[] { maxDoc - 1 });
        }
    }

    private static void AssertCopyOf(int maxDoc, int[] deleted)
    {
        FixedBitSet liveBits = new FixedBitSet(maxDoc);
        liveBits.Set(0, maxDoc);
        SparseFixedBitSet deletedDocs = new SparseFixedBitSet(maxDoc);
        FixedBitSet reference = new FixedBitSet(maxDoc);
        reference.Set(0, maxDoc);
        foreach (int doc in deleted)
        {
            liveBits.Clear(doc);
            deletedDocs.Set(doc);
            reference.Clear(doc);
        }

        DenseLiveDocs dense = DenseLiveDocs.Builder(liveBits, maxDoc).Build();
        SparseLiveDocs sparse = SparseLiveDocs.Builder(deletedDocs, maxDoc).Build();

        AssertEquals(reference, FixedBitSet.CopyOf(dense));
        AssertEquals(reference, FixedBitSet.CopyOf(sparse));
    }

    public virtual void TestCopyOfPaddedDenseLiveDocsPreservesLength()
    {
        int maxDoc = 100;
        FixedBitSet backing = new FixedBitSet(256);
        backing.Set(0, maxDoc);
        backing.Clear(7);
        DenseLiveDocs dense = DenseLiveDocs.Builder(backing, maxDoc).Build();
        AssertEquals(maxDoc, dense.Length());

        FixedBitSet copy = FixedBitSet.CopyOf(dense);

        AssertEquals(dense.Length(), copy.Length());
        AssertEquals(dense.Length() - dense.DeletedCount(), copy.Cardinality());
    }

    public virtual void TestCopyOfPaddedSparseLiveDocsPreservesLength()
    {
        int maxDoc = 100;
        SparseFixedBitSet backing = new SparseFixedBitSet(256);
        backing.Set(7);
        SparseLiveDocs sparse = SparseLiveDocs.Builder(backing, maxDoc).Build();
        AssertEquals(maxDoc, sparse.Length());

        FixedBitSet copy = FixedBitSet.CopyOf(sparse);

        AssertEquals(sparse.Length(), copy.Length());
        AssertEquals(sparse.Length() - sparse.DeletedCount(), copy.Cardinality());
    }

    public virtual void TestRandomized()
    {
        int iters = AtLeast(50);
        for (int iter = 0; iter < iters; iter++)
        {
            int maxDoc = Random().NextInt(10_000) + 1;
            double deletionRate = Random().NextDouble() * 0.5;
            int numDeleted = (int)(maxDoc * deletionRate);

            // Build both representations, plus a reference independent of LiveDocs#get
            FixedBitSet liveBits = new FixedBitSet(maxDoc);
            liveBits.Set(0, maxDoc);
            SparseFixedBitSet deletedDocs = new SparseFixedBitSet(maxDoc);
            FixedBitSet reference = new FixedBitSet(maxDoc);
            reference.Set(0, maxDoc);

            for (int i = 0; i < numDeleted; i++)
            {
                int docId = Random().NextInt(maxDoc);
                liveBits.Clear(docId);
                deletedDocs.Set(docId);
                reference.Clear(docId);
            }

            DenseLiveDocs dense = DenseLiveDocs.Builder(liveBits, maxDoc).Build();
            SparseLiveDocs sparse = SparseLiveDocs.Builder(deletedDocs, maxDoc).Build();

            FixedBitSet denseCopy = FixedBitSet.CopyOf(dense);
            FixedBitSet sparseCopy = FixedBitSet.CopyOf(sparse);

            AssertEquals(reference, denseCopy);
            AssertEquals(reference, sparseCopy);
        }
    }
}
