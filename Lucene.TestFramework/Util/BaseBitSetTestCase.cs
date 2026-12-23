using Lucene.Search;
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

namespace Lucene.Tests.Util;
public abstract class BaseBitSetTestCase<T> : LuceneTestCase
    where T : Lucene.Util.BitSet
{
    /// <summary>
    /// Create a copy of the given {@link BitSet} which has <code>length</code> bits.
    /// </summary>
    public abstract T CopyOf(Lucene.Util.BitSet bs, int length);
    /// <summary>
    /// Create a random set which has <code>numBitsSet</code> of its <code>numBits</code> bits set.
    /// </summary>
    internal static System.BitSet RandomSet(int numBits, int numBitsSet)
    {
        if (Asserts.Enabled && !(numBitsSet <= numBits))
            throw new InvalidOperationException("numBitsSet<=numBits");
        System.BitSet set = new System.BitSet(numBits);
        if (numBitsSet == numBits)
        {
            set.Set(0, numBits);
        }
        else
        {
            Random random = NonAssertingRandom(Random());
            for (int i = 0; i < numBitsSet; ++i)
            {
                while (true)
                {
                    int o = random.NextInt(numBits);
                    if (!set[o])
                    {
                        set.Set(o);
                        break;
                    }
                }
            }
        }

        return set;
    }

    /// <summary>
    /// Same as {@link #randomSet(int, int)} but given a load factor.
    /// </summary>
    internal static System.BitSet RandomSet(int numBits, float percentSet)
    {
        return RandomSet(numBits, (int)((percentSet * numBits)));
    }

    protected virtual void AssertEquals(Lucene.Util.BitSet set1, T set2, int maxDoc)
    {
        for (int i = 0; i < maxDoc; ++i)
        {
            AssertEquals("Different at " + i, set1[i], set2[i]);
        }
    }

    /// <summary>
    /// Test the {@link BitSet#cardinality()} method.
    /// </summary>
    public virtual void TestCardinality()
    {
        int numBits = 1 + Random().NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            AssertEquals(set1.Cardinality(), set2.Cardinality());
        }
    }

    /// <summary>
    /// Test {@link BitSet#prevSetBit(int)}.
    /// </summary>
    public virtual void TestPrevSetBit()
    {
        int numBits = 1 + Random().NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            for (int i = 0; i < numBits; ++i)
            {
                AssertEquals(Convert.ToString(i), set1.PrevSetBit(i), set2.PrevSetBit(i));
            }
        }
    }

    /// <summary>
    /// Test {@link BitSet#nextSetBit(int)}.
    /// </summary>
    public virtual void TestNextSetBit()
    {
        int numBits = 1 + Random().NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            for (int i = 0; i < numBits; ++i)
            {
                AssertEquals(set1.NextSetBit(i), set2.NextSetBit(i));
            }
        }
    }

    /// <summary>
    /// Test {@link BitSet#nextSetBit(int, int)}.
    /// </summary>
    public virtual void TestNextSetBitInRange()
    {
        Random random = Random();
        int numBits = 1 + Random().NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            for (int start = 0; start < numBits; ++start)
            {
                int end = RandomNumbers.RandomIntBetween(random, start + 1, numBits);
                AssertEquals("start=" + start + ", end=" + end + ", numBits=" + numBits, set1.NextSetBit(start, end), set2.NextSetBit(start, end));
            }
        }
    }

    /// <summary>
    /// Test the {@link BitSet#set} method.
    /// </summary>
    public virtual void TestSet()
    {
        Random random = Random();
        int numBits = 1 + random.NextInt(100000);
        Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, 0), numBits);
        T set2 = CopyOf(set1, numBits);
        int iters = 10000 + random.NextInt(10000);
        for (int i = 0; i < iters; ++i)
        {
            int index = random.NextInt(numBits);
            set1.Set(index);
            set2.Set(index);
        }

        AssertEquals(set1, set2, numBits);
    }

    /// <summary>
    /// Test the {@link BitSet#getAndSet} method.
    /// </summary>
    public virtual void TestGetAndSet()
    {
        Random random = Random();
        int numBits = 1 + random.NextInt(100000);
        Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, 0), numBits);
        T set2 = CopyOf(set1, numBits);
        int iters = 10000 + random.NextInt(10000);
        for (int i = 0; i < iters; ++i)
        {
            int index = random.NextInt(numBits);
            bool v1 = set1.GetAndSet(index);
            bool v2 = set2.GetAndSet(index);
            AssertEquals(v1, v2);
        }

        AssertEquals(set1, set2, numBits);
    }

    /// <summary>
    /// Test the {@link BitSet#clear(int)} method.
    /// </summary>
    public virtual void TestClear()
    {
        Random random = Random();
        int numBits = 1 + random.NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            int iters = 1 + random.NextInt(numBits * 2);
            for (int i = 0; i < iters; ++i)
            {
                int index = random.NextInt(numBits);
                set1.Clear(index);
                set2.Clear(index);
            }

            AssertEquals(set1, set2, numBits);
        }
    }

    /// <summary>
    /// Test the {@link BitSet#clear(int,int)} method.
    /// </summary>
    public virtual void TestClearRange()
    {
        Random random = Random();
        int numBits = 1 + random.NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            int iters = AtLeast(random, 10);
            for (int i = 0; i < iters; ++i)
            {
                int from = random.NextInt(numBits);
                int to = random.NextInt(numBits + 1);
                set1.Clear(from, to);
                set2.Clear(from, to);
                AssertEquals(set1, set2, numBits);
            }
        }
    }

    /// <summary>
    /// Test the {@link BitSet#clear()} method.
    /// </summary>
    public virtual void TestClearAll()
    {
        Random random = Random();
        int numBits = 1 + random.NextInt(100000);
        foreach (float percentSet in new float[]
        {
            0,
            0.01F,
            0.1F,
            0.5F,
            0.9F,
            0.99F,
            1F
        }

        )
        {
            Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, percentSet), numBits);
            T set2 = CopyOf(set1, numBits);
            int iters = AtLeast(random, 10);
            for (int i = 0; i < iters; ++i)
            {
                set1.Clear();
                set2.Clear();
                AssertEquals(set1, set2, numBits);
            }
        }
    }

    private DocIdSet RandomCopy(Lucene.Util.BitSet set, int numBits)
    {
        switch (Random().NextInt(5))
        {
            case 0:
                return new BitDocIdSet(set, set.Cardinality());
            case 1:
                return new BitDocIdSet(CopyOf(set, numBits), set.Cardinality());
            case 2:
                RoaringDocIdSet.Builder builder = new RoaringDocIdSet.Builder(numBits);
                for (int i = set.NextSetBit(0); i != DocIdSetIterator.NO_MORE_DOCS; i = i + 1 >= numBits ? DocIdSetIterator.NO_MORE_DOCS : set.NextSetBit(i + 1))
                {
                    builder.Add(i);
                }

                return builder.Build();
            case 3:
                FixedBitSet fbs = new FixedBitSet(numBits);
                fbs.Or(new BitSetIterator(set, 0));
                return new BitDocIdSet(fbs);
            case 4:
                SparseFixedBitSet sfbs = new SparseFixedBitSet(numBits);
                sfbs.Or(new BitSetIterator(set, 0));
                return new BitDocIdSet(sfbs);
            default:
                Fail();
                return null;
                break;
        }
    }

    private void TestOr(float load)
    {
        int numBits = 1 + Random().NextInt(100000);
        // empty
        Lucene.Util.BitSet set1 = new JavaUtilBitSet(RandomSet(numBits, 0), numBits);
        T set2 = CopyOf(set1, numBits);
        int iterations = AtLeast(10);
        for (int iter = 0; iter < iterations; ++iter)
        {
            DocIdSet otherSet = RandomCopy(new JavaUtilBitSet(RandomSet(numBits, load), numBits), numBits);
            DocIdSetIterator otherIterator = otherSet.GetEnumerator();
            if (otherIterator != null)
            {
                set1.Or(otherIterator);
                set2.Or(otherSet.GetEnumerator());
                AssertEquals(set1, set2, numBits);
            }
        }
    }

    /// <summary>
    /// Test {@link BitSet#or(DocIdSetIterator)} on sparse sets.
    /// </summary>
    public virtual void TestOrSparse()
    {
        TestOr(0.001F);
    }

    /// <summary>
    /// Test {@link BitSet#or(DocIdSetIterator)} on dense sets.
    /// </summary>
    public virtual void TestOrDense()
    {
        TestOr(0.5F);
    }

    /// <summary>
    /// Test {@link BitSet#or(DocIdSetIterator)} on a random density.
    /// </summary>
    public virtual void TestOrRandom()
    {
        TestOr(Random().NextFloat());
    }

    private class JavaUtilBitSet : Lucene.Util.BitSet
    {
        private readonly System.BitSet bitSet;
        private readonly int numBits;
        internal JavaUtilBitSet(System.BitSet bitSet, int numBits)
        {
            this.bitSet = bitSet;
            this.numBits = numBits;
        }

        public override void Clear()
        {
            bitSet.Clear();
        }

        public override void Clear(int index)
        {
            bitSet.Clear(index);
        }

        public override bool Get(int index)
        {
            return bitSet[index];
        }

        public override bool GetAndSet(int index)
        {
            bool v = Get(index);
            Set(index);
            return v;
        }

        public override int Length()
        {
            return numBits;
        }

        public override long RamBytesUsed()
        {
            return -1;
        }

        public virtual ICollection<Accountable> GetChildResources()
        {
            return Collections.EmptyList<Accountable>();
        }

        public override void Set(int i)
        {
            bitSet.Set(i);
        }

        public override void Clear(int startIndex, int endIndex)
        {
            if (startIndex >= endIndex)
            {
                return;
            }

            bitSet.Clear(startIndex, endIndex);
        }

        public override int Cardinality()
        {
            return bitSet.Cardinality();
        }

        public override int ApproximateCardinality()
        {
            return bitSet.Cardinality();
        }

        public override int PrevSetBit(int index)
        {
            return bitSet.PreviousSetBit(index);
        }

        public override int NextSetBit(int start, int upperBound)
        {
            int next = bitSet.NextSetBit(start);
            if (next == -1 || next >= upperBound)
            {
                next = DocIdSetIterator.NO_MORE_DOCS;
            }

            return next;
        }

        public override int NextClearBit(int start, int upperBound)
        {
            int next = bitSet.NextClearBit(start);
            if (next == -1 || next >= upperBound)
            {
                next = DocIdSetIterator.NO_MORE_DOCS;
            }

            return next;
        }
    }
}