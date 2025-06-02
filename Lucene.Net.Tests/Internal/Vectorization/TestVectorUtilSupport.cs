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
    private static readonly double DELTA = 1E-3;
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
    private readonly int size;
    public TestVectorUtilSupport(int size)
    {
        this.size = size;
    }

    [ParametersFactory]
    public static IEnumerable<object[]> ParametersFactory()
    {
        return (() => IntStream.Of(VECTOR_SIZES).Boxed().Map(((i) => new object[] { i })).GetEnumerator());
    }

    public virtual void TestFloatVectors()
    {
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

    public virtual void TestBinaryVectors()
    {
        var a = new byte[size];
        var b = new byte[size];
        Random().NextBytes(a);
        Random().NextBytes(b);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
    }

    public virtual void TestBinaryVectorsBoundaries()
    {
        var a = new byte[size];
        var b = new byte[size];
        DummyArrays.Fill(a, byte.MinValue);
        DummyArrays.Fill(b, byte.MinValue);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
        DummyArrays.Fill(a, byte.MaxValue);
        DummyArrays.Fill(b, byte.MaxValue);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
        DummyArrays.Fill(a, byte.MinValue);
        DummyArrays.Fill(b, byte.MaxValue);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
        DummyArrays.Fill(a, byte.MaxValue);
        DummyArrays.Fill(b, byte.MinValue);
        AssertIntReturningProviders(((p) => p.DotProduct(a, b)));
        AssertIntReturningProviders(((p) => p.SquareDistance(a, b)));
        AssertFloatReturningProviders(((p) => p.Cosine(a, b)));
    }

    public virtual void TestInt4DotProduct()
    {
        AssumeTrue("even sizes only", size % 2 == 0);
        var a = new byte[size];
        var b = new byte[size];
        for (int i = 0; i < size; ++i)
        {
            a[i] = (byte)(Random().NextInt(16));
            b[i] = (byte)(Random().NextInt(16));
        }

        AssertIntReturningProviders(((p) => p.Int4DotProduct(a, false, Pack(b), true)));
        AssertIntReturningProviders(((p) => p.Int4DotProduct(Pack(a), true, b, false)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), PANAMA_PROVIDER.GetVectorUtilSupport().Int4DotProduct(a, false, Pack(b), true));
    }

    public virtual void TestInt4DotProductBoundaries()
    {
        AssumeTrue("even sizes only", size % 2 == 0);
        byte MAX_VALUE = 15;
        var a = new byte[size];
        var b = new byte[size];
        DummyArrays.Fill(a, MAX_VALUE);
        DummyArrays.Fill(b, MAX_VALUE);
        AssertIntReturningProviders(((p) => p.Int4DotProduct(a, false, Pack(b), true)));
        AssertIntReturningProviders(((p) => p.Int4DotProduct(Pack(a), true, b, false)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), PANAMA_PROVIDER.GetVectorUtilSupport().Int4DotProduct(a, false, Pack(b), true));
        byte MIN_VALUE = 0;
        DummyArrays.Fill(a, MIN_VALUE);
        DummyArrays.Fill(b, MIN_VALUE);
        AssertIntReturningProviders(((p) => p.Int4DotProduct(a, false, Pack(b), true)));
        AssertIntReturningProviders(((p) => p.Int4DotProduct(Pack(a), true, b, false)));
        AssertEquals(LUCENE_PROVIDER.GetVectorUtilSupport().DotProduct(a, b), PANAMA_PROVIDER.GetVectorUtilSupport().Int4DotProduct(a, false, Pack(b), true));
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

    private void AssertFloatReturningProviders(ToDoubleFunction<VectorUtilSupport> func)
    {
        AssertEquals(func.ApplyAsDouble(LUCENE_PROVIDER.GetVectorUtilSupport()), func.ApplyAsDouble(PANAMA_PROVIDER.GetVectorUtilSupport()), DELTA);
    }

    private void AssertIntReturningProviders(ToIntFunction<VectorUtilSupport> func)
    {
        AssertEquals(func.ApplyAsInt(LUCENE_PROVIDER.GetVectorUtilSupport()), func.ApplyAsInt(PANAMA_PROVIDER.GetVectorUtilSupport()));
    }
}