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
public abstract class StableMSBRadixSorter : MSBRadixSorter
{
    private readonly int[] fixedStartOffsets;
    public StableMSBRadixSorter(int maxLength) : base(maxLength)
    {
        fixedStartOffsets = new int[HISTOGRAM_SIZE];
    }

    /// <summary>
    /// Save the i-th value into the j-th position in temporary storage.
    /// </summary>
    protected abstract void Save(int i, int j);
    /// <summary>
    /// Restore values between i-th and j-th(excluding) in temporary storage into original storage.
    /// </summary>
    protected abstract void Restore(int i, int j);
    protected override Lucene.Util.Sorter GetFallbackSorter(int k)
    {
        return new AnonymousMergeSorter(this, k);
    }

    private sealed class AnonymousMergeSorter : MergeSorter
    {
        protected override void Save(int i, int j)
        {
            this.pclass.Save(i, j);
        }

        protected override void Restore(int i, int j)
        {
            this.pclass.Restore(i, j);
        }

        protected override void Swap(int i, int j)
        {
            this.pclass.Swap(i, j);
        }

        protected override int Compare(int i, int j)
        {
            for (int o = k; o < this.pclass.maxLength; ++o)
            {
                int b1 = this.pclass.ByteAt(i, o);
                int b2 = this.pclass.ByteAt(j, o);
                if (b1 != b2)
                {
                    return b1 - b2;
                }
                else if (b1 == -1)
                {
                    break;
                }
            }

            return 0;
        }

        private readonly StableMSBRadixSorter pclass;
        private readonly int k;
        public AnonymousMergeSorter(StableMSBRadixSorter pclass, int k): base(pclass)
        {
            this.pclass = pclass;
            this.k = k;
        }
    }

    /// <summary>
    /// Reorder elements in stable way, since Dutch sort does not guarantee ordering for same values.
    /// 
    /// <p>When this method returns, startOffsets and endOffsets are equal.
    /// </summary>
    protected override void Reorder(int from, int to, int[] startOffsets, int[] endOffsets, int k)
    {
        Array.Copy(startOffsets, 0, fixedStartOffsets, 0, startOffsets.Length);
        for (int i = 0; i < HISTOGRAM_SIZE; ++i)
        {
            int limit = endOffsets[i];
            for (int h1 = fixedStartOffsets[i]; h1 < limit; h1++)
            {
                int b = GetBucket(from + h1, k);
                int h2 = startOffsets[b]++;
                Save(from + h1, from + h2);
            }
        }

        Restore(from, to);
    }

    /// <summary>
    /// A MergeSorter taking advantage of temporary storage.
    /// </summary>
    internal abstract class MergeSorter : Lucene.Util.Sorter
    {
        public MergeSorter(Org.Apache.Lucene.Util.Sorter pclass)
        {
            this.pclass = pclass;
        }
        public override void Sort(int from, int to)
        {
            CheckRange(from, to);
            MergeSort(from, to);
        }

        private void MergeSort(int from, int to)
        {
            if (to - from < BINARY_SORT_THRESHOLD)
            {
                BinarySort(from, to);
            }
            else
            {
                int mid = (from + to) >>> 1;
                MergeSort(from, mid);
                MergeSort(mid, to);
                Merge(from, to, mid);
            }
        }

        /// <summary>
        /// Save the i-th value into the j-th position in temporary storage.
        /// </summary>
        protected abstract void Save(int i, int j);
        /// <summary>
        /// Restore values between i-th and j-th(excluding) in temporary storage into original storage.
        /// </summary>
        protected abstract void Restore(int i, int j);
        /// <summary>
        /// We tried to expose this to implementations to get a bulk copy optimization. But it did not
        /// bring a noticeable improvement in benchmark as {@code len} is usually small.
        /// </summary>
        private void BulkSave(int from, int tmpFrom, int len)
        {
            for (int i = 0; i < len; i++)
            {
                Save(from + i, tmpFrom + i);
            }
        }

        private void Merge(int from, int to, int mid)
        {
            if (!(to > mid && mid > from))
                Debug.Fail("to>mid&&mid>from");
            if (this.pclass.Compare(mid - 1, mid) <= 0)
            {
                // already sorted.
                return;
            }

            int left = from;
            int right = mid;
            int index = from;
            while (true)
            {
                int cmp = this.pclass.Compare(left, right);
                if (cmp <= 0)
                {
                    Save(left++, index++);
                    if (left == mid)
                    {
                        if (!(index == right))
                            Debug.Fail("index==right");
                        BulkSave(right, index, to - right);
                        break;
                    }
                }
                else
                {
                    Save(right++, index++);
                    if (right == to)
                    {
                        if (!(to - index == mid - left))
                            Debug.Fail("to-index==mid-left");
                        BulkSave(left, index, mid - left);
                        break;
                    }
                }
            }

            Restore(from, to);
        }

        private readonly IComparer<int> pclass;
    }
}