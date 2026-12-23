using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Codecs.Lucene95;
public class TestOffHeapVectorValues : LuceneTestCase
{
    public virtual void TestPrefetchVectorValuesWithMoreThanOneOrds()
    {
        // {1, 2} are consecutive, so they are prefetched with a single read.
        CountingIndexInput byteIndexInput = new CountingIndexInput();
        OffHeapByteVectorValues values = CreateTestByteVectorValues(byteIndexInput);
        values.Prefetch(new int[] { 1, 2, 5 }, 2);
        AssertEquals(1, byteIndexInput.GetPrefetchCount());
        CountingIndexInput floatIndexInput = new CountingIndexInput();
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(floatIndexInput);
        floatValues.Prefetch(new int[] { 1, 2, 5 }, 2);
        AssertEquals(1, floatIndexInput.GetPrefetchCount());

        CountingIndexInput float16IndexInput = new CountingIndexInput();
        OffHeapFloat16VectorValues float16Values = CreateTestFloat16VectorValues(float16IndexInput);
        float16Values.Prefetch(new int[] { 1, 2, 5 }, 2);
        AssertEquals(1, float16IndexInput.GetPrefetchCount());
    }

    public virtual void TestPrefetchCoalescesConsecutiveOrdsOnly()
    {
        // One read per run of consecutive ords: {1, 2, 3}, {7}, {9, 10}.
        CountingIndexInput byteIndexInput = new CountingIndexInput();
        OffHeapByteVectorValues values = CreateTestByteVectorValues(byteIndexInput);
        values.Prefetch(new int[] { 1, 2, 3, 7, 9, 10 }, 6);
        AssertEquals(3, byteIndexInput.GetPrefetchCount());

        // Ords are not sorted here, so no run forms and every ord costs a read.
        CountingIndexInput floatIndexInput = new CountingIndexInput();
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(floatIndexInput);
        floatValues.Prefetch(new int[] { 10, 3, 2, 8 }, 4);
        AssertEquals(4, floatIndexInput.GetPrefetchCount());
    }

    public virtual void TestPrefetchContiguousRun()
    {
        // byteSize is 1 here, so a run of n ords is a single n-byte read at offset ord.
        CountingIndexInput byteIndexInput = new CountingIndexInput();
        OffHeapByteVectorValues values = CreateTestByteVectorValues(byteIndexInput);
        AssertTrue(values.Prefetch(10, 4));
        AssertEquals(1, byteIndexInput.GetPrefetchCount());
        AssertEquals(10, byteIndexInput.lastOffset);
        AssertEquals(4, byteIndexInput.lastLength);

        // A run reaching past the last ord is clamped to the vectors that exist.
        AssertTrue(values.Prefetch(98, 50));
        AssertEquals(2, byteIndexInput.GetPrefetchCount());
        AssertEquals(2, byteIndexInput.lastLength);

        // Nothing to prefetch: out of range ord, or a non-positive count.
        AssertFalse(values.Prefetch(100, 1));
        AssertFalse(values.Prefetch(-1, 1));
        AssertFalse(values.Prefetch(1, 0));
        AssertEquals(2, byteIndexInput.GetPrefetchCount());
    }

    public virtual void TestPrefetchFloat16VectorValues()
    {
        // fp16 stores vectors contiguously by ordinal just like fp32 and byte, so it prefetches the
        // same way: one read per run of consecutive ords.
        CountingIndexInput indexInput = new CountingIndexInput();
        OffHeapFloat16VectorValues values = CreateTestFloat16VectorValues(indexInput);
        AssertTrue(values.Prefetch(3, 2));
        AssertEquals(1, indexInput.GetPrefetchCount());
        AssertEquals(3 * 2, indexInput.lastOffset);
        AssertEquals(2 * 2, indexInput.lastLength);

        values.Prefetch(new int[] { 1, 2, 3, 7 }, 4);
        AssertEquals(3, indexInput.GetPrefetchCount());

        AssertFalse(values.Prefetch(100, 1));
        AssertEquals(3, indexInput.GetPrefetchCount());
    }

    public virtual void TestPrefetchReportsNothingPrefetchedWhenInputDeclinesIt()
    {
        // The default IndexInput#prefetch is a no-op returning false: callers gain nothing by
        // deferring.
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(new NoopPrefetchIndexInput());
        AssertFalse(floatValues.Prefetch(1, 4));
    }

    public virtual void TestPrefetchVectorValuesWithLessThanOneOrds()
    {
        CountingIndexInput byteIndexInput = new CountingIndexInput();
        OffHeapByteVectorValues values = CreateTestByteVectorValues(byteIndexInput);
        values.Prefetch(null, 0);
        AssertEquals(0, byteIndexInput.GetPrefetchCount());
        values.Prefetch(new int[] { 1 }, 1);
        AssertEquals(0, byteIndexInput.GetPrefetchCount());
        CountingIndexInput floatIndexInput = new CountingIndexInput();
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(floatIndexInput);
        floatValues.Prefetch(null, 0);
        AssertEquals(0, floatIndexInput.GetPrefetchCount());
        floatValues.Prefetch(new int[] { 1 }, 1);
        AssertEquals(0, floatIndexInput.GetPrefetchCount());

        CountingIndexInput float16IndexInput = new CountingIndexInput();
        OffHeapFloat16VectorValues float16Values = CreateTestFloat16VectorValues(float16IndexInput);
        float16Values.Prefetch(null, 0);
        AssertEquals(0, float16IndexInput.GetPrefetchCount());
        float16Values.Prefetch(new int[] { 1 }, 1);
        AssertEquals(0, float16IndexInput.GetPrefetchCount());
    }

    public virtual void TestPrefetchBoundedByArrayLength()
    {
        // numOrds may exceed the length of the (reused) scratch array. Prefetch must be bounded by the
        // array length so it only prefetches the available ords instead of running past the array end.
        CountingIndexInput byteIndexInput = new CountingIndexInput();
        OffHeapByteVectorValues values = CreateTestByteVectorValues(byteIndexInput);
        values.Prefetch(new int[] { 1, 3 }, 5);
        AssertEquals(2, byteIndexInput.GetPrefetchCount());
        CountingIndexInput floatIndexInput = new CountingIndexInput();
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(floatIndexInput);
        floatValues.Prefetch(new int[] { 1, 3 }, 5);
        AssertEquals(2, floatIndexInput.GetPrefetchCount());

        CountingIndexInput float16IndexInput = new CountingIndexInput();
        OffHeapFloat16VectorValues float16Values = CreateTestFloat16VectorValues(float16IndexInput);
        // Bounding is independent of coalescing: {1, 2} are consecutive, so the two in-bounds ords form
        // one run and cost a single read, where the ords above use {1, 3} and cost two. Either way the
        // trailing three slots of the length-2 array are never touched.
        float16Values.Prefetch(new int[] { 1, 2 }, 5);
        AssertEquals(1, float16IndexInput.GetPrefetchCount());
    }

    private OffHeapByteVectorValues CreateTestByteVectorValues(IndexInput indexInput)
    {
        return new OffHeapByteVectorValues.DenseOffHeapVectorValues(100, 100, indexInput, 1, null, VectorSimilarityFunction.EUCLIDEAN);
    }

    private OffHeapFloatVectorValues CreateTestFloatVectorValues(IndexInput indexInput)
    {
        return new OffHeapFloatVectorValues.DenseOffHeapVectorValues(100, 100, indexInput, 4, null, VectorSimilarityFunction.EUCLIDEAN);
    }

    private OffHeapFloat16VectorValues CreateTestFloat16VectorValues(IndexInput indexInput)
    {
        return new OffHeapFloat16VectorValues.DenseOffHeapVectorValues(100, 100, indexInput, 2, null, VectorSimilarityFunction.EUCLIDEAN);
    }

    /// <summary>
    /// An input that declines to prefetch, like the default {@link IndexInput#prefetch}.
    /// </summary>
    private sealed class NoopPrefetchIndexInput : CountingIndexInput
    {
        public override bool Prefetch(long offset, long length)
        {
            return false;
        }
    }

    private class CountingIndexInput : IndexInput
    {
        internal AtomicInt32 counter;
        internal long lastOffset = -1;
        internal long lastLength = -1;

        public CountingIndexInput() : base("closing index input")
        {
            counter = new AtomicInt32(0);
        }

        public override bool Prefetch(long offset, long length)
        {
            counter.IncrementAndGet();
            lastOffset = offset;
            lastLength = length;
            return true;
        }

        public virtual int GetPrefetchCount()
        {
            return counter.Get();
        }

        public override void Dispose()
        {
        }

        public override long GetFilePointer()
        {
            return 0;
        }

        public override void Seek(long pos)
        {
        }

        public override long Length()
        {
            return 0;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return null;
        }

        public override byte ReadByte()
        {
            return 0;
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
        }
    }
}