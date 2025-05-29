using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestIndexedDISI : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    // EMPTY blocks are special with regard to jumps as they have size 0
    public virtual void TestEmptyBlocks()
    {
        int B = 65536;
        int maxDoc = B * 11;
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        // block 0: EMPTY
        // block 1: SPARSE
        set.Set(B + 5);
        // block 2: EMPTY
        // block 3: EMPTY
        // block 4: SPARSE
        set.Set(B * 4 + 5);
        for (int i = 0; i < B; i++)
        {
            // block 6: ALL
            set.Set(B * 6 + i);
        }

        for (int i = 0; i < B; i += 3)
        {
            // block 7: DENSE
            set.Set(B * 7 + i);
        }

        for (int i = 0; i < B; i++)
        {
            if (i != 32768)
            {
                // block 8: DENSE (all-1)
                set.Set(B * 8 + i);
            }
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
        }

        // Change the first block to DENSE to see if jump-tables sets to position 0
        set.Set(0);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
        }
    }

    // EMPTY blocks are special with regard to jumps as they have size 0
    public virtual void TestLastEmptyBlocks()
    {
        int B = 65536;
        int maxDoc = B * 3;
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        for (int docID = 0; docID < B * 2; docID++)
        {
            // first 2 blocks are ALL
            set.Set(docID);
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
            AssertAdvanceBeyondEnd(set, dir);
        }
    }

    // Checks that advance after the end of the blocks has been reached has the correct behaviour
    private void AssertAdvanceBeyondEnd(Org.Apache.Lucene.Util.BitSet set, Org.Apache.Lucene.Store.Directory dir)
    {
        int cardinality = set.Cardinality();
        // Not tested here so fixed to isolate factors
        byte denseRankPower = 9;
        int jumpTableentryCount;
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("bar", IOContext.DEFAULT))
        {
            jumpTableentryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, cardinality), @out, denseRankPower);
        }

        using (IndexInput @in = dir.OpenInput("bar", IOContext.DEFAULT))
        {
            BitSetIterator disi2 = new BitSetIterator(set, cardinality);
            int doc = disi2.DocID();
            int index = 0;
            while (doc < cardinality)
            {
                doc = disi2.NextDoc();
                index++;
            }

            IndexedDISI disi = new IndexedDISI(@in, 0L, @in.Length(), jumpTableentryCount, denseRankPower, cardinality);
            // Advance 1 docID beyond end
            AssertFalse("There should be no set bit beyond the valid docID range", disi.AdvanceExact(set.length()));
            disi.Advance(doc); // Should be the special docID signifyin NO_MORE_DOCS from the BitSetIterator
            AssertEquals("The index when advancing beyond the last defined docID should be correct", index, disi.Index() + 1); // disi.index()+1 as the while-loop also counts the NO_MORE_DOCS
        }
    }

    // TODO: can this be toned down?
    public virtual void TestRandomBlocks()
    {
        int BLOCKS = 5;
        Org.Apache.Lucene.Util.BitSet set = CreateSetWithRandomBlocks(BLOCKS);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
        }
    }

    // When doing merges in Lucene80NormsProducer, IndexedDISI are created from slices where the
    // offset is not 0
    public virtual void TestPositionNotZero()
    {
        int BLOCKS = 10;
        byte denseRankPower = Rarely() ? -1 : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        Org.Apache.Lucene.Util.BitSet set = CreateSetWithRandomBlocks(BLOCKS);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int cardinality = set.Cardinality();
            int jumpTableEntryCount;
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                jumpTableEntryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, cardinality), @out, denseRankPower);
            }

            using (IndexInput fullInput = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                IndexInput blockData = IndexedDISI.CreateBlockSlice(fullInput, "blocks", 0, fullInput.Length(), jumpTableEntryCount);
                blockData.Seek(Random().NextInt((int)(blockData.Length())));
                RandomAccessInput jumpTable = IndexedDISI.CreateJumpTable(fullInput, 0, fullInput.Length(), jumpTableEntryCount);
                IndexedDISI disi = new IndexedDISI(blockData, jumpTable, jumpTableEntryCount, denseRankPower, cardinality);
                // This failed at some point during LUCENE-8585 development as it did not reset the slice
                // position
                disi.AdvanceExact(BLOCKS * 65536 - 1);
            }
        }
    }

    private Org.Apache.Lucene.Util.BitSet CreateSetWithRandomBlocks(int blockCount)
    {
        int B = 65536;
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(blockCount * B);
        for (int block = 0; block < blockCount; block++)
        {
            switch (Random().NextInt(4))
            {
                case 0:
                {
                    // EMPTY
                    break;
                }

                case 1:
                {
                    // ALL
                    for (int docID = block * B; docID < (block + 1) * B; docID++)
                    {
                        set.Set(docID);
                    }

                    break;
                }

                case 2:
                {
                    // SPARSE ( < 4096 )
                    for (int docID = block * B; docID < (block + 1) * B; docID += 101)
                    {
                        set.Set(docID);
                    }

                    break;
                }

                case 3:
                {
                    // DENSE ( >= 4096 )
                    for (int docID = block * B; docID < (block + 1) * B; docID += 3)
                    {
                        set.Set(docID);
                    }

                    break;
                }

                default:
                    throw new InvalidOperationException("Modulo logic error: there should only be 4 possibilities");
                    break;
            }
        }

        return set;
    }

    private void DoTestAllSingleJump(Org.Apache.Lucene.Util.BitSet set, Org.Apache.Lucene.Store.Directory dir)
    {
        int cardinality = set.Cardinality();
        byte denseRankPower = Rarely() ? -1 : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        long length;
        int jumpTableentryCount;
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
        {
            jumpTableentryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, cardinality), @out, denseRankPower);
            length = @out.GetFilePointer();
        }

        using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
        {
            for (int i = 0; i < set.length(); i++)
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableentryCount, denseRankPower, cardinality);
                AssertEquals("The bit at " + i + " should be correct with advanceExact", set[i], disi.AdvanceExact(i));
                IndexedDISI disi2 = new IndexedDISI(@in, 0L, length, jumpTableentryCount, denseRankPower, cardinality);
                disi2.Advance(i);
                // Proper sanity check with jump tables as an error could make them seek backwards
                AssertTrue("The docID should at least be " + i + " after advance(" + i + ") but was " + disi2.DocID(), i <= disi2.DocID());
                if (set[i])
                {
                    AssertEquals("The docID should be present with advance", i, disi2.DocID());
                }
                else
                {
                    AssertNotSame("The docID should not be present with advance", i, disi2.DocID());
                }
            }
        }
    }

    public virtual void TestOneDoc()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        set.Set(Random().NextInt(maxDoc));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestTwoDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        set.Set(Random().NextInt(maxDoc));
        set.Set(Random().NextInt(maxDoc));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestAllDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        FixedBitSet set = new FixedBitSet(maxDoc);
        set[1] = maxDoc;
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestHalfFull()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Org.Apache.Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        for (int i = Random().NextInt(2); i < maxDoc; i += TestUtil.NextInt(Random(), 1, 3))
        {
            set.Set(i);
        }

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestDocRange()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < 10; ++iter)
            {
                int maxDoc = TestUtil.NextInt(Random(), 1, 1000000);
                FixedBitSet set = new FixedBitSet(maxDoc);
                int start = Random().NextInt(maxDoc);
                int end = TestUtil.NextInt(Random(), start + 1, maxDoc);
                set[start] = end;
                DoTest(set, dir);
            }
        }
    }

    public virtual void TestSparseDenseBoundary()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            FixedBitSet set = new FixedBitSet(200000);
            int start = 65536 + Random().NextInt(100);
            byte denseRankPower = Rarely() ? -1 : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
            // we set MAX_ARRAY_LENGTH bits so the encoding will be sparse
            set[start] = start + IndexedDISI.MAX_ARRAY_LENGTH;
            long length;
            int jumpTableEntryCount;
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("sparse", IOContext.DEFAULT))
            {
                jumpTableEntryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, IndexedDISI.MAX_ARRAY_LENGTH), @out, denseRankPower);
                length = @out.GetFilePointer();
            }

            using (IndexInput @in = dir.OpenInput("sparse", IOContext.DEFAULT))
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableEntryCount, denseRankPower, IndexedDISI.MAX_ARRAY_LENGTH);
                AssertEquals(start, disi.NextDoc());
                AssertEquals(IndexedDISI.Method.SPARSE, disi.method);
            }

            DoTest(set, dir);
            // now we set one more bit so the encoding will be dense
            set.Set(start + IndexedDISI.MAX_ARRAY_LENGTH + Random().NextInt(100));
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("bar", IOContext.DEFAULT))
            {
                IndexedDISI.WriteBitSet(new BitSetIterator(set, IndexedDISI.MAX_ARRAY_LENGTH + 1), @out, denseRankPower);
                length = @out.GetFilePointer();
            }

            using (IndexInput @in = dir.OpenInput("bar", IOContext.DEFAULT))
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableEntryCount, denseRankPower, IndexedDISI.MAX_ARRAY_LENGTH + 1);
                AssertEquals(start, disi.NextDoc());
                AssertEquals(IndexedDISI.Method.DENSE, disi.method);
            }

            DoTest(set, dir);
        }
    }

    public virtual void TestOneDocMissing()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 1000000);
        FixedBitSet set = new FixedBitSet(maxDoc);
        set[0] = maxDoc;
        set.Clear(Random().NextInt(maxDoc));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestFewMissingDocs()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int numIters = AtLeast(10);
            for (int iter = 0; iter < numIters; ++iter)
            {
                int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
                FixedBitSet set = new FixedBitSet(maxDoc);
                set[0] = maxDoc;
                int numMissingDocs = TestUtil.NextInt(Random(), 2, 1000);
                for (int i = 0; i < numMissingDocs; ++i)
                {
                    set.Clear(Random().NextInt(maxDoc));
                }

                DoTest(set, dir);
            }
        }
    }

    public virtual void TestDenseMultiBlock()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            // 10 blocks
            int maxDoc = 10 * 65536;
            FixedBitSet set = new FixedBitSet(maxDoc);
            for (int i = 0; i < maxDoc; i += 2)
            {
                // Set every other to ensure dense
                set.Set(i);
            }

            DoTest(set, dir);
        }
    }

    public virtual void TestIllegalDenseRankPower()
    {
        // Legal values
        foreach (byte denseRankPower in new byte[]
        {
            -1,
            7,
            8,
            9,
            10,
            11,
            12,
            13,
            14,
            15
        }

        )
        {
            CreateAndOpenDISI(denseRankPower, denseRankPower);
        }

        // Illegal values
        foreach (byte denseRankPower in new byte[]
        {
            -2,
            0,
            1,
            6,
            16
        }

        )
        {
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                CreateAndOpenDISI(denseRankPower, (byte)(8)); // Illegal write, legal read (should not reach read)
            }));
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                CreateAndOpenDISI((byte)(8), denseRankPower); // Legal write, illegal read (should reach read)
            }));
        }
    }

    private void CreateAndOpenDISI(byte denseRankPowerWrite, byte denseRankPowerRead)
    {
        Org.Apache.Lucene.Util.BitSet set = new FixedBitSet(10);
        set.Set(set.length() - 1);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            long length;
            int jumpTableEntryCount = -1;
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                jumpTableEntryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, set.Cardinality()), @out, denseRankPowerWrite);
                length = @out.GetFilePointer();
            }

            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                new IndexedDISI(@in, 0L, length, jumpTableEntryCount, denseRankPowerRead, set.Cardinality());
            } // This tests the legality of the denseRankPower only, so we don't do anything with the disi
        }
    }

    public virtual void TestOneDocMissingFixed()
    {
        int maxDoc = 9699;
        byte denseRankPower = Rarely() ? -1 : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        FixedBitSet set = new FixedBitSet(maxDoc);
        set[0] = maxDoc;
        set.Clear(1345);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int cardinality = set.Cardinality();
            long length;
            int jumpTableentryCount;
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                jumpTableentryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, cardinality), @out, denseRankPower);
                length = @out.GetFilePointer();
            }

            int step = 16000;
            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableentryCount, denseRankPower, cardinality);
                BitSetIterator disi2 = new BitSetIterator(set, cardinality);
                AssertAdvanceEquality(disi, disi2, step);
            }
        }
    }

    public virtual void TestRandom()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int numIters = AtLeast(3);
            for (int i = 0; i < numIters; ++i)
            {
                DoTestRandom(dir);
            }
        }
    }

    private void DoTestRandom(Org.Apache.Lucene.Store.Directory dir)
    {
        Random random = Random();
        int maxStep = TestUtil.NextInt(random, 1, 1 << TestUtil.NextInt(random, 2, 20));
        int numDocs = TestUtil.NextInt(random, 1, Math.Min(100000, (int.MaxValue - 1) / maxStep));
        Org.Apache.Lucene.Util.BitSet docs = new SparseFixedBitSet(numDocs * maxStep + 1);
        int lastDoc = -1;
        for (int doc = -1, i = 0; i < numDocs; ++i)
        {
            doc += TestUtil.NextInt(random, 1, maxStep);
            docs.Set(doc);
            lastDoc = doc;
        }

        int maxDoc = lastDoc + TestUtil.NextInt(random, 1, 100);
        Org.Apache.Lucene.Util.BitSet set = BitSet.Of(new BitSetIterator(docs, docs.ApproximateCardinality()), maxDoc);
        DoTest(set, dir);
    }

    private void DoTest(Org.Apache.Lucene.Util.BitSet set, Org.Apache.Lucene.Store.Directory dir)
    {
        int cardinality = set.Cardinality();
        byte denseRankPower = Rarely() ? -1 : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        long length;
        int jumpTableentryCount;
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
        {
            jumpTableentryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, cardinality), @out, denseRankPower);
            length = @out.GetFilePointer();
        }

        using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
        {
            IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableentryCount, denseRankPower, cardinality);
            BitSetIterator disi2 = new BitSetIterator(set, cardinality);
            AssertSingleStepEquality(disi, disi2);
        }

        foreach (int step in new int[]
        {
            1,
            10,
            100,
            1000,
            10000,
            100000
        }

        )
        {
            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableentryCount, denseRankPower, cardinality);
                BitSetIterator disi2 = new BitSetIterator(set, cardinality);
                AssertAdvanceEquality(disi, disi2, step);
            }
        }

        foreach (int step in new int[]
        {
            10,
            100,
            1000,
            10000,
            100000
        }

        )
        {
            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableentryCount, denseRankPower, cardinality);
                BitSetIterator disi2 = new BitSetIterator(set, cardinality);
                int disi2length = set.length();
                AssertAdvanceExactRandomized(disi, disi2, disi2length, step);
            }
        }

        dir.DeleteFile("foo");
    }

    private void AssertAdvanceExactRandomized(IndexedDISI disi, BitSetIterator disi2, int disi2length, int step)
    {
        int index = -1;
        Random random = Random();
        for (int target = 0; target < disi2length;)
        {
            target += TestUtil.NextInt(random, 0, step);
            int doc = disi2.DocID();
            while (doc < target)
            {
                doc = disi2.NextDoc();
                index++;
            }

            bool exists = disi.AdvanceExact(target);
            AssertEquals(doc == target, exists);
            if (exists)
            {
                AssertEquals(index, disi.Index());
            }
            else if (random.NextBoolean())
            {
                AssertEquals(doc, disi.NextDoc());
                // This is a bit strange when doc == NO_MORE_DOCS as the index overcounts in the disi2
                // while-loop
                AssertEquals(index, disi.Index());
                target = doc;
            }
        }
    }

    private void AssertSingleStepEquality(IndexedDISI disi, BitSetIterator disi2)
    {
        int i = 0;
        for (int doc = disi2.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = disi2.NextDoc())
        {
            AssertEquals(doc, disi.NextDoc());
            AssertEquals(i++, disi.Index());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, disi.NextDoc());
    }

    private void AssertAdvanceEquality(IndexedDISI disi, BitSetIterator disi2, int step)
    {
        int index = -1;
        while (true)
        {
            int target = disi2.DocID() + step;
            int doc;
            do
            {
                doc = disi2.NextDoc();
                index++;
            }
            while (doc < target);
            AssertEquals(doc, disi.Advance(target));
            if (doc == DocIdSetIterator.NO_MORE_DOCS)
            {
                break;
            }

            AssertEquals("Expected equality using step " + step + " at docID " + doc, index, disi.Index());
        }
    }
}