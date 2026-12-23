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

namespace Lucene.Internal.Vectorization;
public class TestVectorUtilSupport : BaseVectorizationTestCase
{
    private static readonly int[] VECTOR_SIZES = new[]
    {
        1,
        4,
        6,
        8,
        13,
        16,
        25,
        32,
        64,
        100,
        128,
        207,
        256,
        300,
        512,
        702,
        1024,
        1536,
        2046,
        2048,
        4096,
        4098
    };

    private double delta;
    public static IEnumerable<object[]> ParametersFactory()
    {
        return WrapperUtils.Create(() => IntStream.Of(VECTOR_SIZES).Boxed().Map(((i) => new object[] { i })).GetEnumerator());
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestFloatVectors(int size)
    {
        delta = 1E-5 * size;
        var a = new float[size];
        var b = new float[size];
        for (int i = 0; i < size; ++i)
        {
            a[i] = Random().NextFloat();
            b[i] = Random().NextFloat();
        }

        AssertFloatReturningProviders(((p) => p.DotProduct(a, b)));
        AssertFloatReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestBinaryVectors(int size)
    {
        delta = 1E-5 * size;
        var a = new byte[size];
        var b = new byte[size];
        Random().NextBytes(a);
        Random().NextBytes(b);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestBinaryVectorsBoundaries(int size)
    {
        delta = 1E-5 * size;
        var a = new byte[size];
        var b = new byte[size];
        DummyArrays.Fill(a, unchecked((byte)sbyte.MinValue));
        DummyArrays.Fill(b, unchecked((byte)sbyte.MinValue));
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
        DummyArrays.Fill(a, (byte)sbyte.MaxValue);
        DummyArrays.Fill(b, (byte)sbyte.MaxValue);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
        DummyArrays.Fill(a, unchecked((byte)sbyte.MinValue));
        DummyArrays.Fill(b, (byte)sbyte.MaxValue);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
        DummyArrays.Fill(a, (byte)sbyte.MaxValue);
        DummyArrays.Fill(b, unchecked((byte)sbyte.MinValue));
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestUint8Vectors(int size)
    {
        delta = 1E-5 * size;
        var a = new byte[size];
        var b = new byte[size];
        Random().NextBytes(a);
        Random().NextBytes(b);
        AssertIntReturningProviders(((p) => p.Uint8DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Uint8SquareDistance(a, b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestUint8VectorsBoundaries(int size)
    {
        delta = 1E-5 * size;
        var a = new byte[size];
        var b = new byte[size];
        DummyArrays.Fill(a, unchecked((byte)sbyte.MinValue));
        DummyArrays.Fill(b, unchecked((byte)sbyte.MinValue));
        AssertIntReturningProviders(((p) => p.Uint8DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Uint8SquareDistance(a, b)));
        DummyArrays.Fill(a, (byte)sbyte.MaxValue);
        DummyArrays.Fill(b, (byte)sbyte.MaxValue);
        AssertIntReturningProviders(((p) => p.Uint8DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Uint8SquareDistance(a, b)));
        DummyArrays.Fill(a, unchecked((byte)sbyte.MinValue));
        DummyArrays.Fill(b, (byte)sbyte.MaxValue);
        AssertIntReturningProviders(((p) => p.Uint8DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Uint8SquareDistance(a, b)));
        DummyArrays.Fill(a, (byte)sbyte.MaxValue);
        DummyArrays.Fill(b, unchecked((byte)sbyte.MinValue));
        AssertIntReturningProviders(((p) => p.Uint8DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Uint8SquareDistance(a, b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4DotProduct(int size)
    {
        delta = 1E-5 * size;
        AssumeTrue("even sizes only", size % 2 == 0);
        var a = new byte[size];
        var b = new byte[size];
        for (int i = 0; i < size; ++i)
        {
            a[i] = (byte)(Random().NextInt(16));
            b[i] = (byte)(Random().NextInt(16));
        }

        AssertIntReturningProviders(((p) => p.Int4DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Int4DotProductSinglePacked(a, Pack(b))));
        AssertIntReturningProviders(((p) => p.Int4DotProductSinglePacked(b, Pack(a))));
        AssertIntReturningProviders(((p) => p.Int4DotProductBothPacked(Pack(a), Pack(b))));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProduct(a, b));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductSinglePacked(a, Pack(b)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductSinglePacked(b, Pack(a)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductBothPacked(Pack(a), Pack(b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4Unpack(int size)
    {
        byte[] packed = new byte[size];
        Random().NextBytes(packed);
        byte[] expected = new byte[size * 2];
        byte[] actual = new byte[expected.Length];
        LUCENE_PROVIDER.GetVectorUtilSupport().Int4Unpack(packed, expected);
        VectorUtilSupport().Int4Unpack(packed, actual);
        AssertArrayEquals(expected, actual);
    }

    public virtual void TestExpand8()
    {
        int[] actual = new int[256];
        for (int i = 0; i < actual.Length; i++)
        {
            actual[i] = Random().NextInt();
        }
        int[] expected = (int[])actual.Clone();
        LUCENE_PROVIDER.GetVectorUtilSupport().Expand8(expected);
        VectorUtilSupport().Expand8(actual);
        AssertArrayEquals(expected, actual);
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4DotProductBoundaries(int size)
    {
        delta = 1E-5 * size;
        AssumeTrue("even sizes only", size % 2 == 0);
        byte MAX_VALUE = 15;
        var a = new byte[size];
        var b = new byte[size];
        DummyArrays.Fill(a, MAX_VALUE);
        DummyArrays.Fill(b, MAX_VALUE);
        AssertIntReturningProviders(((p) => p.Int4DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Int4DotProductSinglePacked(a, Pack(b))));
        AssertIntReturningProviders(((p) => p.Int4DotProductSinglePacked(b, Pack(a))));
        AssertIntReturningProviders(((p) => p.Int4DotProductBothPacked(Pack(a), Pack(b))));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProduct(a, b));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductSinglePacked(a, Pack(b)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductSinglePacked(b, Pack(a)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductBothPacked(Pack(a), Pack(b)));
        byte MIN_VALUE = 0;
        DummyArrays.Fill(a, MIN_VALUE);
        DummyArrays.Fill(b, MIN_VALUE);
        AssertIntReturningProviders(((p) => p.Int4DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.Int4DotProductSinglePacked(a, Pack(b))));
        AssertIntReturningProviders(((p) => p.Int4DotProductSinglePacked(b, Pack(a))));
        AssertIntReturningProviders(((p) => p.Int4DotProductBothPacked(Pack(a), Pack(b))));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProduct(a, b));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductSinglePacked(a, Pack(b)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductSinglePacked(b, Pack(a)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), VectorUtilSupport().Int4DotProductBothPacked(Pack(a), Pack(b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4SquareDistance(int size)
    {
        delta = 1E-5 * size;
        AssumeTrue("even sizes only", size % 2 == 0);
        var a = new byte[size];
        var b = new byte[size];
        for (int i = 0; i < size; ++i)
        {
            a[i] = (byte)(Random().NextInt(16));
            b[i] = (byte)(Random().NextInt(16));
        }

        AssertIntReturningProviders(((p) => p.Int4SquareDistance(a, b)));
        AssertIntReturningProviders(((p) => p.Int4SquareDistanceSinglePacked(a, Pack(b))));
        AssertIntReturningProviders(((p) => p.Int4SquareDistanceSinglePacked(b, Pack(a))));
        AssertIntReturningProviders(((p) => p.Int4SquareDistanceBothPacked(Pack(a), Pack(b))));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistance(a, b));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistanceSinglePacked(a, Pack(b)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistanceSinglePacked(b, Pack(a)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistanceBothPacked(Pack(a), Pack(b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4SquareDistanceBoundaries(int size)
    {
        delta = 1E-5 * size;
        AssumeTrue("even sizes only", size % 2 == 0);
        byte MAX_VALUE = 15;
        var a = new byte[size];
        DummyArrays.Fill(a, MAX_VALUE);
        byte MIN_VALUE = 0;
        var b = new byte[size];
        DummyArrays.Fill(b, MIN_VALUE);
        AssertIntReturningProviders(((p) => p.Int4SquareDistance(a, b)));
        AssertIntReturningProviders(((p) => p.Int4SquareDistanceSinglePacked(a, Pack(b))));
        AssertIntReturningProviders(((p) => p.Int4SquareDistanceSinglePacked(b, Pack(a))));
        AssertIntReturningProviders(((p) => p.Int4SquareDistanceBothPacked(Pack(a), Pack(b))));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistance(a, b));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistanceSinglePacked(a, Pack(b)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistanceSinglePacked(b, Pack(a)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().SquareDistance(a, b), VectorUtilSupport().Int4SquareDistanceBothPacked(Pack(a), Pack(b)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4BitDotProduct(int size)
    {
        delta = 1E-5 * size;
        var binaryQuantized = new byte[size];
        var int4Quantized = new byte[size * 4];
        Random().NextBytes(binaryQuantized);
        Random().NextBytes(int4Quantized);
        AssertLongReturningProviders(((p) => p.Int4BitDotProduct(int4Quantized, binaryQuantized)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4BitDotProductBoundaries(int size)
    {
        delta = 1E-5 * size;
        var binaryQuantized = new byte[size];
        var int4Quantized = new byte[size * 4];
        DummyArrays.Fill(binaryQuantized, (byte)sbyte.MaxValue);
        DummyArrays.Fill(int4Quantized, (byte)sbyte.MaxValue);
        AssertLongReturningProviders(((p) => p.Int4BitDotProduct(int4Quantized, binaryQuantized)));
        DummyArrays.Fill(binaryQuantized, unchecked((byte)sbyte.MinValue));
        DummyArrays.Fill(int4Quantized, unchecked((byte)sbyte.MinValue));
        AssertLongReturningProviders(((p) => p.Int4BitDotProduct(int4Quantized, binaryQuantized)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4DibitDotProduct(int size)
    {
        delta = 1E-5 * size;
        var dibitQuantized = new byte[size];
        var int4Quantized = new byte[size * 2];
        Random().NextBytes(dibitQuantized);
        Random().NextBytes(int4Quantized);
        AssertLongReturningProviders(((p) => p.Int4DibitDotProduct(int4Quantized, dibitQuantized)));
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestInt4DibitDotProductBoundaries(int size)
    {
        delta = 1E-5 * size;
        var dibitQuantized = new byte[size];
        var int4Quantized = new byte[size * 2];
        DummyArrays.Fill(dibitQuantized, (byte)sbyte.MaxValue);
        DummyArrays.Fill(int4Quantized, (byte)sbyte.MaxValue);
        AssertLongReturningProviders(((p) => p.Int4DibitDotProduct(int4Quantized, dibitQuantized)));
        DummyArrays.Fill(dibitQuantized, unchecked((byte)sbyte.MinValue));
        DummyArrays.Fill(int4Quantized, unchecked((byte)sbyte.MinValue));
        AssertLongReturningProviders(((p) => p.Int4DibitDotProduct(int4Quantized, dibitQuantized)));
    }

    internal static byte[] Pack(byte[] unpacked)
    {
        int len = (unpacked.Length + 1) / 2;
        var packed = new byte[len];
        for (int i = 0; i < len; i++)
        {
            packed[i] = (byte)((unpacked[i] << 4 | unpacked[packed.Length + i]));
        }

        return packed;
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestMinMaxScalarQuantize(int size)
    {
        delta = 1E-5 * size;
        Random r = Random();
        float min = r.NextFloat(-1, 1);
        float max = r.NextFloat(min, 1);
        // 8 bit quantization here
        float divisor = (float)(((1 << 8) - 1));
        float scale = divisor / (max - min);
        float alpha = (max - min) / divisor;
        float[] vector = new float[size];
        for (int i = 0; i < vector.Length; i++)
        {
            vector[i] = (r.NextFloat() * (max - min)) + min;
        }

        IList<byte[]> outputs = new List<byte[]>();
        AssertFloatReturningProviders(((p) =>
        {
            byte[] output = new byte[size];
            outputs.Add(output);
            return p.MinMaxScalarQuantize(vector, output, scale, alpha, min, max);
        }));
        // check the outputs are identical
        for (int o = 1; o < outputs.Count; o++)
        {
            AssertArrayEquals(outputs.GetFirst(), outputs[o]);
        }

        // check recalculation too
        float newMax = max * 2;
        float newMin = min / 2;
        float newScale = divisor / (newMax - newMin);
        float newAlpha = (newMax - newMin) / divisor;
        AssertFloatReturningProviders(((p) => p.RecalculateScalarQuantizationOffset(outputs.GetFirst(), alpha, min, newScale, newAlpha, newMin, newMax)));
    }

    protected virtual VectorUtilSupport VectorUtilSupport()
    {
        return PANAMA_OR_NATIVE_PROVIDER.GetVectorUtilSupport();
    }

    private void AssertFloatReturningProviders(ToDoubleFunction<VectorUtilSupport> func)
    {
        double luceneProviderResults = func(LUCENE_PROVIDER.GetVectorUtilSupport());
        double panamaProviderResults = func(VectorUtilSupport());
        double delta = Math.Max(this.delta, this.delta * Math.Max(luceneProviderResults, panamaProviderResults));
        AssertEquals(luceneProviderResults, panamaProviderResults, delta);
    }

    private void AssertIntReturningProviders(ToIntFunction<VectorUtilSupport> func)
    {
        AssertEquals(func(LUCENE_PROVIDER.GetVectorUtilSupport()), func(VectorUtilSupport()));
    }

    private void AssertLongReturningProviders(ToLongFunction<VectorUtilSupport> func)
    {
        AssertEquals(func(LUCENE_PROVIDER.GetVectorUtilSupport()), func(VectorUtilSupport()));
    }
}