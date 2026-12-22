using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Codecs.Lucene90;
public class TestIndexedDISI : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    // EMPTY blocks are special with regard to jumps as they have size 0
    [Nightly]
    public virtual void TestEmptyBlocks()
    {
        int B = 65536;
        int maxDoc = B * 11;
        Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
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

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
        }

        // Change the first block to DENSE to see if jump-tables sets to position 0
        set.Set(0);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
        }
    }

    // EMPTY blocks are special with regard to jumps as they have size 0
    public virtual void TestLastEmptyBlocks()
    {
        int B = 65536;
        int maxDoc = B * 3;
        Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        for (int docID = 0; docID < B * 2; docID++)
        {
            // first 2 blocks are ALL
            set.Set(docID);
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
            AssertAdvanceBeyondEnd(set, dir);
        }
    }

    // Checks that advance after the end of the blocks has been reached has the correct behaviour
    private void AssertAdvanceBeyondEnd(Lucene.Util.BitSet set, Lucene.Store.Directory dir)
    {
        int cardinality = set.Cardinality();
        // Not tested here so fixed to isolate factors
        byte denseRankPower = 9;
        int jumpTableentryCount;
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bar", IOContext.DEFAULT))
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
            AssertFalse("There should be no set bit beyond the valid docID range", disi.AdvanceExact(set.Length()));
            disi.Advance(doc); // Should be the special docID signifyin NO_MORE_DOCS from the BitSetIterator
            AssertEquals("The index when advancing beyond the last defined docID should be correct", index, disi.Index() + 1);
        }
    }

    // TODO: can this be toned down?
    [Nightly]
    public virtual void TestRandomBlocks()
    {
        int BLOCKS = 5;
        Lucene.Util.BitSet set = CreateSetWithRandomBlocks(BLOCKS);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestAllSingleJump(set, dir);
        }
    }

    // When doing merges in Lucene80NormsProducer, IndexedDISI are created from slices where the
    // offset is not 0
    public virtual void TestPositionNotZero()
    {
        int BLOCKS = 10;
        byte denseRankPower = Rarely() ? unchecked((byte)-1) : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        Lucene.Util.BitSet set = CreateSetWithRandomBlocks(BLOCKS);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int cardinality = set.Cardinality();
            int jumpTableEntryCount;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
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

    private Lucene.Util.BitSet CreateSetWithRandomBlocks(int blockCount)
    {
        int B = 65536;
        Lucene.Util.BitSet set = new SparseFixedBitSet(blockCount * B);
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

    private void DoTestAllSingleJump(Lucene.Util.BitSet set, Lucene.Store.Directory dir)
    {
        int cardinality = set.Cardinality();
        byte denseRankPower = Rarely() ? unchecked((byte)(-1)) : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        long length;
        int jumpTableentryCount;
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
        {
            jumpTableentryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, cardinality), @out, denseRankPower);
            length = @out.GetFilePointer();
        }

        using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
        {
            for (int i = 0; i < set.Length(); i++)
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
        Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        set.Set(Random().NextInt(maxDoc));
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestTwoDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        set.Set(Random().NextInt(maxDoc));
        set.Set(Random().NextInt(maxDoc));
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestAllDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        FixedBitSet set = new FixedBitSet(maxDoc);
        set.Set(1, maxDoc);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestHalfFull()
    {
        int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
        Lucene.Util.BitSet set = new SparseFixedBitSet(maxDoc);
        for (int i = Random().NextInt(2); i < maxDoc; i += TestUtil.NextInt(Random(), 1, 3))
        {
            set.Set(i);
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestDocRange()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            for (int iter = 0; iter < 10; ++iter)
            {
                int maxDoc = TestUtil.NextInt(Random(), 1, 1000000);
                FixedBitSet set = new FixedBitSet(maxDoc);
                int start = Random().NextInt(maxDoc);
                int end = TestUtil.NextInt(Random(), start + 1, maxDoc);
                set.Set(start, end);
                DoTest(set, dir);
            }
        }
    }

    public virtual void TestSparseDenseBoundary()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            FixedBitSet set = new FixedBitSet(200000);
            int start = 65536 + Random().NextInt(100);
            byte denseRankPower = Rarely() ? unchecked((byte)(-1)) : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
            // we set MAX_ARRAY_LENGTH bits so the encoding will be sparse
            set.Set(start, start + IndexedDISI.MAX_ARRAY_LENGTH);
            long length;
            int jumpTableEntryCount;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("sparse", IOContext.DEFAULT))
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
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bar", IOContext.DEFAULT))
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
        set.Set(0, maxDoc);
        set.Clear(Random().NextInt(maxDoc));
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            DoTest(set, dir);
        }
    }

    public virtual void TestFewMissingDocs()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numIters = AtLeast(10);
            for (int iter = 0; iter < numIters; ++iter)
            {
                int maxDoc = TestUtil.NextInt(Random(), 1, 100000);
                FixedBitSet set = new FixedBitSet(maxDoc);
                set.Set(0, maxDoc);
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
        using (Lucene.Store.Directory dir = NewDirectory())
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

    public virtual void TestDenseBitSizeLessThanBlockSize()
    {
        byte denseRankPower = (byte)((Random().NextInt(7) + 7));
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            // initialize a maxDoc that is less than IndexedDISI.BLOCK_SIZE
            int maxDoc = Random().NextInt(4096 * 2, 65536);
            FixedBitSet set = new FixedBitSet(maxDoc);
            for (int i = 0; i < maxDoc; i += 2)
            {
                // Set every other to ensure dense
                set.Set(i);
            }

            // this should always be 0 given that maxDoc < BLOCK_SIZE
            int jumpTableEntryCount;
            long length;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
            {
                jumpTableEntryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, set.Cardinality()), @out, denseRankPower);
                length = @out.GetFilePointer();
                AssertTrue("jumpTableEntryCount should be 0 for dense bitsets with size < BLOCK_SIZE", 0 == jumpTableEntryCount);
            }

            using (IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT))
            {
                IndexedDISI disi = new IndexedDISI(@in, 0L, length, jumpTableEntryCount, denseRankPower, set.Cardinality());
                FixedBitSet disiSet = new FixedBitSet(maxDoc);
                // This would throw IOOB if bitset size is not handled correctly as per #14882
                disiSet.Or(disi);
            }
        }
    }

    public virtual void TestIllegalDenseRankPower()
    {
        // Legal values
        foreach (byte denseRankPower in new byte[]
        {
            unchecked((byte)-1),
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
            unchecked((byte)-2),
            0,
            1,
            6,
            16
        }

        )
        {
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                CreateAndOpenDISI(denseRankPower, (byte)(8)); // Illegal write, legal read (should not reach read)
            }));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                CreateAndOpenDISI((byte)(8), denseRankPower); // Legal write, illegal read (should reach read)
            }));
        }
    }

    private void CreateAndOpenDISI(byte denseRankPowerWrite, byte denseRankPowerRead)
    {
        Lucene.Util.BitSet set = new FixedBitSet(10);
        set.Set(set.Length() - 1);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            long length;
            int jumpTableEntryCount = -1;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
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
        byte denseRankPower = Rarely() ? unchecked((byte)(-1)) : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        FixedBitSet set = new FixedBitSet(maxDoc);
        set.Set(0, maxDoc);
        set.Clear(1345);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int cardinality = set.Cardinality();
            long length;
            int jumpTableentryCount;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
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

    [Nightly]
    public virtual void TestRandom()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numIters = AtLeast(3);
            for (int i = 0; i < numIters; ++i)
            {
                DoTestRandom(dir);
            }
        }
    }

    private void DoTestRandom(Lucene.Store.Directory dir)
    {
        Random random = Random();
        int maxStep = TestUtil.NextInt(random, 1, 1 << TestUtil.NextInt(random, 2, 20));
        int numDocs = TestUtil.NextInt(random, 1, Math.Min(100000, (int.MaxValue - 1) / maxStep));
        Lucene.Util.BitSet docs = new SparseFixedBitSet(numDocs * maxStep + 1);
        int lastDoc = -1;
        for (int doc = -1, i = 0; i < numDocs; ++i)
        {
            doc += TestUtil.NextInt(random, 1, maxStep);
            docs.Set(doc);
            lastDoc = doc;
        }

        int maxDoc = lastDoc + TestUtil.NextInt(random, 1, 100);
        Lucene.Util.BitSet set = Util.BitSet.Of(new BitSetIterator(docs, docs.ApproximateCardinality()), maxDoc);
        DoTest(set, dir);
    }

    private void DoTest(Lucene.Util.BitSet set, Lucene.Store.Directory dir)
    {
        int cardinality = set.Cardinality();
        byte denseRankPower = Rarely() ? unchecked((byte)(-1)) : (byte)((Random().NextInt(7) + 7)); // sane + chance of disable
        long length;
        int jumpTableentryCount;
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT))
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
                int disi2length = set.Length();
                AssertAdvanceExactRandomized(disi, disi2, disi2length, step);
            }
        }

        foreach (int step in new int[]
        {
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
                int disi2length = set.Length();
                AssertIntoBitsetRandomized(disi, disi2, disi2length, step);
            }
        }

        foreach (int step in new int[]
        {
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
                int disi2length = set.Length();
                AssertDocIDRunEndRandomized(disi, disi2, disi2length, step);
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

    private void AssertIntoBitsetRandomized(IndexedDISI disi, BitSetIterator disi2, int disi2length, int step)
    {
        int index = -1;
        FixedBitSet set1 = new FixedBitSet(step);
        FixedBitSet set2 = new FixedBitSet(step);
        for (int upTo = 0; upTo < disi2length;)
        {
            int lastUpTo = upTo;
            upTo += TestUtil.NextInt(Random(), 0, step);
            int offset = TestUtil.NextInt(Random(), lastUpTo, upTo);
            if (disi.DocID() < offset)
            {
                disi.Advance(offset);
            }

            int doc = disi2.DocID();
            while (doc < offset)
            {
                index++;
                doc = disi2.NextDoc();
            }

            while (doc < upTo)
            {
                set2.Set(doc - offset);
                index++;
                doc = disi2.NextDoc();
            }

            disi.IntoBitSet(upTo, set1, offset);
            AssertEquals(index, disi.Index());
            AssertEquals(disi2.DocID(), disi.DocID());
            BitSetIterator expected = new BitSetIterator(set2, set2.Cardinality());
            BitSetIterator actual = new BitSetIterator(set1, set1.Cardinality());
            for (int expectedDoc = expected.NextDoc(); expectedDoc != DocIdSetIterator.NO_MORE_DOCS; expectedDoc = expected.NextDoc())
            {
                int actualDoc = actual.NextDoc();
                // plus offset for better message.
                AssertEquals(expectedDoc + offset, actualDoc + offset);
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, actual.NextDoc());
            if (disi2.DocID() != DocIdSetIterator.NO_MORE_DOCS)
            {
                AssertEquals(disi2.NextDoc(), disi.NextDoc());
                AssertEquals(++index, disi.Index());
            }

            set1.Clear();
            set2.Clear();
        }
    }

    private void AssertDocIDRunEndRandomized(IndexedDISI disi, BitSetIterator disi2, int disi2length, int step)
    {
        for (int target = 0; target < disi2length;)
        {
            target += TestUtil.NextInt(Random(), 0, step);
            if (disi.DocID() < target)
            {
                disi.Advance(target);
                disi2.Advance(target);
                AssertEquals(disi2.DocID(), disi.DocID());
                int end = disi.DocIDRunEnd();
                AssertNotEquals(0, end);
                for (int it = disi.DocID(); it != DocIdSetIterator.NO_MORE_DOCS && it + 1 < end; it++)
                {
                    AssertEquals(it + 1, disi.NextDoc());
                    AssertEquals(it + 1, disi2.NextDoc());
                }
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