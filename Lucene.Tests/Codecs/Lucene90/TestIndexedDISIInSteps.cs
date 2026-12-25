using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// Our own: <see cref="IndexedDISI"/> has some of what follows in memory and answers from there. One iterator is asked in steps of any size, also for
/// documents that are not there, over blocks of each kind and over blocks that are missing.
/// </summary>
public class TestIndexedDISIInSteps : LuceneTestCase
{
    private const int BlockSize = 1 << 16;

    // The last documents of a missing block come right before a block of which only the header was read.
    public virtual void TestEndOfAMissingBlock()
    {
        var set = new FixedBitSet(3 * BlockSize);
        for (int doc = 0; doc < BlockSize; doc += 2)
        {
            set.Set(doc);
            set.Set(2 * BlockSize + doc);
        }

        Check(set, (disi, _) =>
        {
            AssertTrue(disi.AdvanceExact(BlockSize - 2));
            AssertFalse(disi.AdvanceExact(BlockSize + 4000));
            for (int doc = 2 * BlockSize - 70; doc < 2 * BlockSize; doc++)
            {
                AssertFalse("document " + doc, disi.AdvanceExact(doc));
            }

            AssertTrue(disi.AdvanceExact(2 * BlockSize));
            AssertEquals(BlockSize / 2, disi.Index);
        });
    }

    public virtual void TestAnySteps()
    {
        for (int round = 0; round < 12; round++)
        {
            FixedBitSet set = AnySet();
            Check(set, (disi, rank) =>
            {
                bool exact = Random().NextBoolean(), both = Random().NextInt(3) == 0;
                int step = 1, end = set.Length;
                for (int target = Random().NextInt(100); target < end; target += 1 + Random().NextInt(step))
                {
                    if (Random().NextInt(20) == 0)
                    {
                        // what is wrong is wrong where a block ends or begins
                        target = Math.Min(end - 1, Math.Max(target, (target | BlockSize - 1) - 100 + Random().NextInt(200)));
                    }

                    if (Random().NextInt(50) == 0)
                    {
                        step = new[] { 1, 4, 60, 500, 5000, 70_000, 200_000 }[Random().NextInt(7)];
                        exact = both ? Random().NextBoolean() : exact;
                    }

                    if (exact)
                    {
                        AssertEquals("document " + target, set[target], disi.AdvanceExact(target));
                        AssertEquals(target, disi.DocID);
                        if (!set[target])
                        {
                            continue;
                        }
                    }
                    else
                    {
                        if (target <= disi.DocID)
                        {
                            continue;
                        }

                        int next = set.NextSetBit(target);
                        AssertEquals("from document " + target, next, disi.Advance(target));
                        target = next;
                        if (target == DocIdSetIterator.NoMoreDocs)
                        {
                            break;
                        }
                    }

                    AssertEquals("place of document " + target, rank(target), disi.Index);
                    int runEnd = disi.DocIDRunEnd;
                    AssertTrue(runEnd > target && runEnd <= set.Length && set.Cardinality(target, runEnd) == runEnd - target);
                    if (!exact && Random().NextInt(40) == 0)
                    {
                        int upTo = Math.Min(end, target + 1 + Random().NextInt(100_000));
                        var found = new FixedBitSet(upTo - target);
                        disi.IntoBitSet(upTo, found, target);
                        AssertEquals(set.Cardinality(target, upTo), found.Cardinality());
                        target = disi.DocID;
                        AssertEquals(upTo < end ? set.NextSetBit(upTo) : DocIdSetIterator.NoMoreDocs, target);
                        if (target == DocIdSetIterator.NoMoreDocs)
                        {
                            break;
                        }

                        AssertEquals("place of document " + target, rank(target), disi.Index);
                    }
                }
            });
        }
    }

    private static FixedBitSet AnySet()
    {
        int blocks = TestUtil.NextInt(Random(), 1, 6);
        var set = new FixedBitSet(blocks * BlockSize);
        for (int block = 0; block < blocks; block++)
        {
            int first = block * BlockSize, kind = Random().NextInt(6);
            switch (kind)
            {
                case 0: // missing
                    break;
                case 1: // complete
                    set.Set(first, first + BlockSize);
                    break;
                case 2: // a run
                    set.Set(first + Random().NextInt(BlockSize / 2), first + BlockSize / 2 + 1 + Random().NextInt(BlockSize / 2));
                    break;
                default: // from a few to most
                    int gap = new[] { 2, 3, 10, 200, 5000 }[Random().NextInt(5)];
                    for (int doc = Random().NextInt(gap); doc < BlockSize; doc += 1 + Random().NextInt(gap))
                    {
                        set.Set(first + doc);
                    }

                    break;
            }
        }

        if (set.Cardinality() == 0)
        {
            set.Set(Random().NextInt(set.Length));
        }

        return set;
    }

    private static void Check(FixedBitSet set, Action<IndexedDISI, Func<int, int>> walk)
    {
        var before = new int[(set.Length >> 6) + 1];
        for (int i = 0; i < set.Length >> 6; i++)
        {
            before[i + 1] = before[i] + LongUtils.BitCount(set.Bits[i]);
        }

        byte denseRankPower = Random().NextBoolean() ? (byte)255 : (byte)TestUtil.NextInt(Random(), 7, 15);
        using Directory dir = NewDirectory();
        short jumpTableEntryCount;
        using (IndexOutput output = dir.CreateOutput("set", IOContext.Default))
        {
            jumpTableEntryCount = IndexedDISI.WriteBitSet(new BitSetIterator(set, set.Cardinality()), output, denseRankPower);
        }

        using IndexInput input = dir.OpenInput("set", IOContext.Default);
        for (int i = 0; i < 6; i++)
        {
            walk(new IndexedDISI(input, 0L, input.Length, jumpTableEntryCount, denseRankPower, set.Cardinality()), doc => before[doc >> 6] + LongUtils.BitCount(set.Bits[doc >> 6] & (1L << doc) - 1));
        }
    }
}
