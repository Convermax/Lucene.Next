using Lucene.Codecs;
using Lucene.Util;
using static Lucene.Util.ArrayUtil;
using Lucene.Util.Packed;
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

namespace Lucene.Util.Bkd;
public sealed class MutablePointTreeReaderUtils
{
    internal MutablePointTreeReaderUtils()
    {
    }

    /// <summary>
    /// Sort the given {@link MutablePointTree} based on its packed value then doc ID.
    /// </summary>
    public static void Sort(BKDConfig config, int maxDoc, MutablePointTree reader, int from, int to)
    {
        bool sortedByDocID = true;
        int prevDoc = 0;
        for (int i = from; i < to; ++i)
        {
            int doc = reader.GetDocID(i);
            if (doc < prevDoc)
            {
                sortedByDocID = false;
                break;
            }

            prevDoc = doc;
        }

        // No need to tie break on doc IDs if already sorted by doc ID, since we use a stable sort.
        // This should be a common situation as IndexWriter accumulates data in doc ID order when
        // index sorting is not enabled.
        int bitsPerDocId = sortedByDocID ? 0 : PackedInts.BitsRequired(maxDoc - 1);
        new AnonymousStableMSBRadixSorter(config.PackedBytesLength() + (bitsPerDocId + 7) / 8, reader, config, bitsPerDocId).Sort(from, to);
    }

    private sealed class AnonymousStableMSBRadixSorter : StableMSBRadixSorter
    {
        protected override void Swap(int i, int j)
        {
            reader.Swap(i, j);
        }

        protected override void Save(int i, int j)
        {
            reader.Save(i, j);
        }

        protected override void Restore(int i, int j)
        {
            reader.Restore(i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            if (k < config.PackedBytesLength())
            {
                return (int)(uint)(reader.GetByteAt(i, k));
            }
            else
            {
                int shift = bitsPerDocId - ((k - config.PackedBytesLength() + 1) << 3);
                return (reader.GetDocID(i) >>> Math.Max(0, shift)) & 0xff;
            }
        }

        private readonly int maxLength;
        private readonly MutablePointTree reader;
        private readonly BKDConfig config;
        private readonly // No need to tie break on doc IDs if already sorted by doc ID, since we use a stable sort.
        // This should be a common situation as IndexWriter accumulates data in doc ID order when
        // index sorting is not enabled.
        int bitsPerDocId;
        public AnonymousStableMSBRadixSorter(int maxLength, MutablePointTree reader, BKDConfig config, // No need to tie break on doc IDs if already sorted by doc ID, since we use a stable sort.
        // This should be a common situation as IndexWriter accumulates data in doc ID order when
        // index sorting is not enabled.
        int bitsPerDocId) : base(maxLength)
        {
            this.reader = reader;
            this.config = config;
            this.bitsPerDocId = bitsPerDocId;
        }
    }

    /// <summary>
    /// Sort points on the given dimension.
    /// </summary>
    public static void SortByDim(BKDConfig config, int sortedDim, int[] commonPrefixLengths, MutablePointTree reader, int from, int to, BytesRef scratch1, BytesRef scratch2)
    {
        Lucene.Util.ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(config.bytesPerDim);
        int start = sortedDim * config.bytesPerDim;
        // No need for a fancy radix sort here, this is called on the leaves only so
        // there are not many values to sort
        new AnonymousIntroSorter(scratch1, reader, scratch2, comparator, start, config).Sort(from, to);
    }

    private sealed class AnonymousIntroSorter : IntroSorter
    {
        internal readonly BytesRef pivot;
        internal int pivotDoc = -1;
        protected override void Swap(int i, int j)
        {
            reader.Swap(i, j);
        }

        protected override void SetPivot(int i)
        {
            reader.GetValue(i, pivot);
            pivotDoc = reader.GetDocID(i);
        }

        protected override int ComparePivot(int j)
        {
            reader.GetValue(j, scratch2);
            int cmp = comparator(pivot.bytes, pivot.offset + start, scratch2.bytes, scratch2.offset + start);
            if (cmp == 0)
            {
                cmp = DummyArrays.CompareUnsigned(pivot.bytes, pivot.offset + config.PackedIndexBytesLength(), pivot.offset + config.PackedBytesLength(), scratch2.bytes, scratch2.offset + config.PackedIndexBytesLength(), scratch2.offset + config.PackedBytesLength());
                if (cmp == 0)
                {
                    cmp = pivotDoc - reader.GetDocID(j);
                }
            }

            return cmp;
        }

        private readonly BytesRef scratch1;
        private readonly MutablePointTree reader;
        private readonly BytesRef scratch2;
        private readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
        private readonly int start;
        private readonly BKDConfig config;
        public AnonymousIntroSorter(BytesRef scratch1, MutablePointTree reader, BytesRef scratch2, Lucene.Util.ArrayUtil.ByteArrayComparator comparator, int start, BKDConfig config)
        {
            this.scratch1 = scratch1;
            this.reader = reader;
            this.scratch2 = scratch2;
            this.comparator = comparator;
            this.start = start;
            this.config = config;
            pivot = scratch1;
        }
    }

    /// <summary>
    /// Partition points around {@code mid}. All values on the left must be less than or equal to it
    /// and all values on the right must be greater than or equal to it.
    /// </summary>
    public static void Partition(BKDConfig config, int maxDoc, int splitDim, int commonPrefixLen, MutablePointTree reader, int from, int to, int mid, BytesRef scratch1, BytesRef scratch2)
    {
        int dimOffset = splitDim * config.bytesPerDim + commonPrefixLen;
        int dimCmpBytes = config.bytesPerDim - commonPrefixLen;
        int dataCmpBytes = (config.numDims - config.numIndexDims) * config.bytesPerDim + dimCmpBytes;
        int bitsPerDocId = PackedInts.BitsRequired(maxDoc - 1);
        new AnonymousRadixSelector(dataCmpBytes + (bitsPerDocId + 7) / 8, splitDim, config, dimCmpBytes, reader, dimOffset, dataCmpBytes, bitsPerDocId, scratch2, scratch1).Select(from, to, mid);
    }

    private sealed class AnonymousIntroSelector : IntroSelector
    {
        internal readonly BytesRef pivot;
        internal int pivotDoc;
        protected override void Swap(int i, int j)
        {
            reader.Swap(i, j);
        }

        protected override void SetPivot(int i)
        {
            reader.GetValue(i, pivot);
            pivotDoc = reader.GetDocID(i);
        }

        protected override int ComparePivot(int j)
        {
            if (k < dimCmpBytes)
            {
                reader.GetValue(j, scratch2);
                int cmp = dimComparator(pivot.bytes, pivot.offset + dimStart, scratch2.bytes, scratch2.offset + dimStart);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            if (k < dataCmpBytes)
            {
                reader.GetValue(j, scratch2);
                int cmp = DummyArrays.CompareUnsigned(pivot.bytes, pivot.offset + dataStart, pivot.offset + dataEnd, scratch2.bytes, scratch2.offset + dataStart, scratch2.offset + dataEnd);
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return pivotDoc - reader.GetDocID(j);
        }

        private readonly int k;
        private readonly Lucene.Util.ArrayUtil.ByteArrayComparator dimComparator;
        private readonly int dimStart;
        private readonly int dataStart;
        private readonly int dataEnd;
        private readonly MutablePointTree reader;
        private readonly BytesRef scratch2;
        private readonly BytesRef scratch1;
        private readonly int dimCmpBytes;
        private readonly int dataCmpBytes;

        public AnonymousIntroSelector(int k, Lucene.Util.ArrayUtil.ByteArrayComparator dimComparator, int dimStart, int dataStart, int dataEnd, MutablePointTree reader, BytesRef scratch2, BytesRef scratch1, int dimCmpBytes, int dataCmpBytes)
        {
            this.k = k;
            this.dimComparator = dimComparator;
            this.dimStart = dimStart;
            this.dataStart = dataStart;
            this.dataEnd = dataEnd;
            this.reader = reader;
            this.scratch2 = scratch2;
            this.scratch1 = scratch1;
            this.dimCmpBytes = dimCmpBytes;
            this.dataCmpBytes = dataCmpBytes;
            pivot = scratch1;
        }
    }

    private sealed class AnonymousRadixSelector : RadixSelector
    {
        protected override Selector GetFallbackSelector(int k)
        {
            int dimStart = splitDim * config.bytesPerDim;
            int dataStart = (k < dimCmpBytes) ? config.PackedIndexBytesLength() : config.PackedIndexBytesLength() + k - dimCmpBytes;
            int dataEnd = config.numDims * config.bytesPerDim;
            Lucene.Util.ArrayUtil.ByteArrayComparator dimComparator = ArrayUtil.GetUnsignedComparator(config.bytesPerDim);
            return new AnonymousIntroSelector(k, dimComparator, dimStart, dataStart, dataEnd, reader,scratch2, scratch1, dimCmpBytes, dataCmpBytes);
        }

        protected override void Swap(int i, int j)
        {
            reader.Swap(i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            if (k < dimCmpBytes)
            {
                return (int)(uint)(reader.GetByteAt(i, dimOffset + k));
            }
            else if (k < dataCmpBytes)
            {
                return (int)(uint)(reader.GetByteAt(i, config.PackedIndexBytesLength() + k - dimCmpBytes));
            }
            else
            {
                int shift = bitsPerDocId - ((k - dataCmpBytes + 1) << 3);
                return (reader.GetDocID(i) >>> Math.Max(0, shift)) & 0xff;
            }
        }

        private readonly int maxLength;
        private readonly int splitDim;
        private readonly BKDConfig config;
        private readonly int dimCmpBytes;
        private readonly MutablePointTree reader;
        private readonly int dimOffset;
        private readonly int dataCmpBytes;
        private readonly int bitsPerDocId;
        private readonly BytesRef scratch2;
        private readonly BytesRef scratch1;

        public AnonymousRadixSelector(int maxLength, int splitDim, BKDConfig config, int dimCmpBytes, MutablePointTree reader, int dimOffset, int dataCmpBytes, int bitsPerDocId, BytesRef scratch2, BytesRef scratch1) : base(maxLength)
        {
            this.splitDim = splitDim;
            this.config = config;
            this.dimCmpBytes = dimCmpBytes;
            this.reader = reader;
            this.dimOffset = dimOffset;
            this.dataCmpBytes = dataCmpBytes;
            this.bitsPerDocId = bitsPerDocId;
            this.scratch2 = scratch2;
            this.scratch1 = scratch1;
        }
    }
}