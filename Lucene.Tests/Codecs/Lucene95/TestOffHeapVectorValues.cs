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
        CountingIndexInput byteIndexInput = new CountingIndexInput();
        OffHeapByteVectorValues values = CreateTestByteVectorValues(byteIndexInput);
        values.Prefetch(new int[] { 1, 2, 5 }, 2);
        AssertEquals(2, byteIndexInput.GetPrefetchCount());
        CountingIndexInput floatIndexInput = new CountingIndexInput();
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(floatIndexInput);
        floatValues.Prefetch(new int[] { 1, 2, 5 }, 2);
        AssertEquals(2, floatIndexInput.GetPrefetchCount());

        CountingIndexInput float16IndexInput = new CountingIndexInput();
        OffHeapFloat16VectorValues float16Values = CreateTestFloat16VectorValues(float16IndexInput);
        float16Values.Prefetch(new int[] { 1, 2, 5 }, 2);
        AssertEquals(2, float16IndexInput.GetPrefetchCount());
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
        values.Prefetch(new int[] { 1, 2 }, 5);
        AssertEquals(2, byteIndexInput.GetPrefetchCount());
        CountingIndexInput floatIndexInput = new CountingIndexInput();
        OffHeapFloatVectorValues floatValues = CreateTestFloatVectorValues(floatIndexInput);
        floatValues.Prefetch(new int[] { 1, 2 }, 5);
        AssertEquals(2, floatIndexInput.GetPrefetchCount());

        CountingIndexInput float16IndexInput = new CountingIndexInput();
        OffHeapFloat16VectorValues float16Values = CreateTestFloat16VectorValues(float16IndexInput);
        float16Values.Prefetch(new int[] { 1, 2 }, 5);
        AssertEquals(2, float16IndexInput.GetPrefetchCount());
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

    private sealed class CountingIndexInput : IndexInput
    {
        internal AtomicInt32 counter;
        public CountingIndexInput() : base("closing index input")
        {
            counter = new AtomicInt32(0);
        }

        public override bool Prefetch(long offset, long length)
        {
            counter.IncrementAndGet();
            return true;
        }

        public int GetPrefetchCount()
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