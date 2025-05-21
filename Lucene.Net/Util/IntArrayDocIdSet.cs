using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util;
public sealed class IntArrayDocIdSet : DocIdSet
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(IntArrayDocIdSet));
    private readonly int[] docs;
    private readonly int length;
    /// <summary>
    /// Build an IntArrayDocIdSet by an int array and len.
    /// </summary>
    /// <param name = "docs">A docs array whose length need to be greater than the param len. It needs to be
    ///     sorted from 0(inclusive) to the len(exclusive), and the len-th doc in docs need to be
    ///     {@link DocIdSetIterator#NO_MORE_DOCS}.</param>
    /// <param name = "len">The valid docs length in array.</param>
    public IntArrayDocIdSet(int[] docs, int len)
    {
        if (docs[len] != DocIdSetIterator.NO_MORE_DOCS)
        {
            throw new ArgumentException();
        }

        if (!(AssertArraySorted(docs, len)))
            Debug.Fail("IntArrayDocIdSet need docs to be sorted" + DummyArrays.ToString(ArrayUtil.CopyOfSubArray(docs, 0, len)));
        this.docs = docs;
        this.length = len;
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

    internal class IntArrayDocIdSetIterator : DocIdSetIterator
    {
        private readonly int[] docs;
        private readonly int length;
        private int i = 0;
        private int doc = -1;
        internal IntArrayDocIdSetIterator(int[] docs, int length)
        {
            this.docs = docs;
            this.length = length;
        }

        public override int DocID()
        {
            return doc;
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

        public override long Cost()
        {
            return length;
        }
    }
}