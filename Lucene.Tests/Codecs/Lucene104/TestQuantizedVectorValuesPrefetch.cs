using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsReader;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene104;
/// <summary>
/// The {@code FloatVectorValues} handed out for a quantized field wraps the raw full-precision
/// values. Any of these wrappers that forwards {@code vectorValue()} but not {@link
/// KnnVectorValues#prefetch(int, int)} inherits the no-op default instead, which silently leaves
/// full-precision rescoring at one outstanding read per candidate. Nothing else fails, so these
/// assertions are the only thing that catches a dropped override.
/// </summary>
public class TestQuantizedVectorValuesPrefetch : LuceneTestCase
{
    public virtual void TestScalarQuantizedValuesPrefetchRawVectors()
    {
        RecordingFloatVectorValues raw = new RecordingFloatVectorValues();
        // The quantized side is unused by prefetch, which reads the raw vectors.
        ScalarQuantizedVectorValues values = new ScalarQuantizedVectorValues(raw, null);

        AssertTrue(values.Prefetch(7, 3));
        AssertEquals(1, raw.calls);
        AssertEquals(7, raw.lastOrd);
        AssertEquals(3, raw.lastCount);
    }

    public virtual void TestScalarQuantizedFloat16ValuesPrefetchRawVectors()
    {
        RecordingFloat16VectorValues raw = new RecordingFloat16VectorValues();
        ScalarQuantizedFloat16VectorValues values = new ScalarQuantizedFloat16VectorValues(raw, null);

        AssertTrue(values.Prefetch(2, 5));
        AssertEquals(1, raw.calls);
        AssertEquals(2, raw.lastOrd);
        AssertEquals(5, raw.lastCount);
    }

    public virtual void TestNormalizedValuesPrefetchUnderlyingVectors()
    {
        RecordingFloatVectorValues @delegate = new RecordingFloatVectorValues();
        NormalizedFloatVectorValues values = new NormalizedFloatVectorValues(@delegate);

        AssertTrue(values.Prefetch(4, 2));
        AssertEquals(1, @delegate.calls);
        AssertEquals(4, @delegate.lastOrd);
        AssertEquals(2, @delegate.lastCount);
    }

    /// <summary>
    /// Records what a wrapper forwards, and claims the prefetch was issued.
    /// </summary>
    private class RecordingFloatVectorValues : FloatVectorValues
    {
        internal int calls;
        internal int lastOrd = -1;
        internal int lastCount = -1;

        public override bool Prefetch(int ord, int count)
        {
            calls++;
            lastOrd = ord;
            lastCount = count;
            return true;
        }

        public override float[] VectorValue(int ord)
        {
            return new float[Dimension()];
        }

        public override FloatVectorValues Copy()
        {
            return this;
        }

        public override int Dimension()
        {
            return 4;
        }

        public override int Size()
        {
            return 16;
        }
    }

    private class RecordingFloat16VectorValues : Float16VectorValues
    {
        internal int calls;
        internal int lastOrd = -1;
        internal int lastCount = -1;

        public override bool Prefetch(int ord, int count)
        {
            calls++;
            lastOrd = ord;
            lastCount = count;
            return true;
        }

        public override short[] VectorValue(int ord)
        {
            return new short[Dimension()];
        }

        public override Float16VectorValues Copy()
        {
            return this;
        }

        public override int Dimension()
        {
            return 4;
        }

        public override int Size()
        {
            return 16;
        }
    }
}
