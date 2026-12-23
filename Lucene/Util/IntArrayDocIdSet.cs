using Lucene.Search;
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
public sealed class IntArrayDocIdSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntArrayDocIdSet));
    private readonly int[] docs;
    private readonly int length;
    internal IntArrayDocIdSet(int[] docs, int length)
    {
        if (docs[length] != DocIdSetIterator.NO_MORE_DOCS)
        {
            throw new ArgumentException();
        }

        this.docs = docs;
        if (Asserts.Enabled && !(AssertArraySorted(docs, length)))
            throw new InvalidOperationException("IntArrayDocIdSet need docs to be sorted" + DummyArrays.ToString(ArrayUtil.CopyOfSubArray(docs, 0, length)));
        this.length = length;
    }

    private static bool AssertArraySorted(int[] docs, int length)
    {
        for (int i = 1; i < length; i++)
        {
            if (docs[i] < docs[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    public override long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(docs);
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return new IntArrayDocIdSetIterator(docs, length);
    }

    internal class IntArrayDocIdSetIterator : AbstractDocIdSetIterator
    {
        private readonly int[] docs;
        private readonly int length;
        private int i = 0;
        internal IntArrayDocIdSetIterator(int[] docs, int length)
        {
            this.docs = docs;
            this.length = length;
        }

        public override int NextDoc()
        {
            return doc = docs[i++];
        }

        public override int Advance(int target)
        {
            int bound = 1;
            // given that we use this for small arrays only, this is very unlikely to overflow
            while (i + bound < length && docs[i + bound] < target)
            {
                bound *= 2;
            }

            i = DummyArrays.BinarySearch(docs, i + bound / 2, Math.Min(i + bound + 1, length), target);
            if (i < 0)
            {
                i = -1 - i;
            }

            return doc = docs[i++];
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (doc >= upTo)
            {
                return;
            }

            int from = i - 1;
            int to = VectorUtil.FindNextGEQ(docs, upTo, from, length);
            for (int i = from; i < to; ++i)
            {
                bitSet.Set(docs[i] - offset);
            }

            doc = docs[to];
            i = to + 1;
        }

        public override long Cost()
        {
            return length;
        }
    }
}