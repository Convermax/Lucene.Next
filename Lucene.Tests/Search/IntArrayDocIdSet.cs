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

namespace Lucene.Search;
internal class IntArrayDocIdSet : DocIdSet
{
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

    public override DocIdSetIterator GetEnumerator()
    {
        return new AnonymousAbstractDocIdSetIterator(this);
    }

    private sealed class AnonymousAbstractDocIdSetIterator : AbstractDocIdSetIterator
    {
        internal int i = 0;
        public override int NextDoc()
        {
            return doc = this.pclass.docs[i++];
        }

        public override int Advance(int target)
        {
            int bound = 1;
            // given that we use this for small arrays only, this is very unlikely to overflow
            while (i + bound < this.pclass.length && this.pclass.docs[i + bound] < target)
            {
                bound *= 2;
            }

            i = DummyArrays.BinarySearch(this.pclass.docs, i + bound / 2, Math.Min(i + bound + 1, this.pclass.length), target);
            if (i < 0)
            {
                i = -1 - i;
            }

            return doc = this.pclass.docs[i++];
        }

        public override long Cost()
        {
            return this.pclass.length;
        }

        private readonly IntArrayDocIdSet pclass;
        public AnonymousAbstractDocIdSetIterator(IntArrayDocIdSet pclass)
        {
            this.pclass = pclass;
        }
    }

    public override long RamBytesUsed()
    {
        throw new NotSupportedException();
    }
}