using static Org.Apache.Lucene.Index.VectorSimilarityFunction;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Codecs.Lucene99;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Hnsw;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Hnsw;
public class TestFlatVectorScorer : LuceneTestCase
{
    internal static volatile AtomicInt32 count = new AtomicInt32();
    internal readonly FlatVectorsScorer flatVectorsScorer;
    internal readonly ThrowingSupplier<Org.Apache.Lucene.Store.Directory> newDirectory;
    public TestFlatVectorScorer(FlatVectorsScorer flatVectorsScorer, ThrowingSupplier<Org.Apache.Lucene.Store.Directory> newDirectory)
    {
        this.flatVectorsScorer = flatVectorsScorer;
        this.newDirectory = newDirectory;
    }

    public static IEnumerable<object[]> ParametersFactory()
    {
        var scorers = List.Of(DefaultFlatVectorScorer.INSTANCE, new Lucene99ScalarQuantizedVectorScorer(new DefaultFlatVectorScorer()), FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
        var dirs = List.Of(TestFlatVectorScorer.NewDirectory(), (() => new MMapDirectory(CreateTempDir(count.GetAndIncrement() + "-"))));
        IList<object[]> objs = new List();
        foreach (var scorer in scorers)
        {
            foreach (var dir in dirs)
            {
                objs.Add(new object[] { scorer, dir });
            }
        }

        return objs;
    }

    public virtual void TestDefaultOrMemSegScorer()
    {
        var scorer = FlatVectorScorerUtil.GetLucene99FlatVectorsScorer();
        AssertThat(scorer.ToString(), Is(OneOf("DefaultFlatVectorScorer()", "Lucene99MemorySegmentFlatVectorsScorer()")));
    }

    // Tests that the creation of another scorer does not disturb previous scorers
    public virtual void TestMultipleByteScorers()
    {
        byte[] vec0 = new byte[]
        {
            0,
            0,
            0,
            0
        };
        byte[] vec1 = new byte[]
        {
            1,
            1,
            1,
            1
        };
        byte[] vec2 = new byte[]
        {
            15,
            15,
            15,
            15
        };
        string fileName = "testMultipleByteScorers";
        using (Org.Apache.Lucene.Store.Directory dir = newDirectory.Get())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(Concat(vec0, vec1, vec2), 0, vec0.Length * 3);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                var vectorValues = ByteVectorValues(4, 3, @in, EUCLIDEAN);
                var ss = flatVectorsScorer.GetRandomVectorScorerSupplier(EUCLIDEAN, vectorValues);
                var scorerAgainstOrd0 = ss.Scorer(0);
                var firstScore = scorerAgainstOrd0.Score(1);
                var scorerAgainstOrd2 = ss.Scorer(2);
                var scoreAgain = scorerAgainstOrd0.Score(1);
                AssertThat(scoreAgain, EqualTo(firstScore));
            }
        }
    }

    // Tests that the creation of another scorer does not perturb previous scorers
    public virtual void TestMultipleFloatScorers()
    {
        float[] vec0 = new float[]
        {
            0,
            0,
            0,
            0
        };
        float[] vec1 = new float[]
        {
            1,
            1,
            1,
            1
        };
        float[] vec2 = new float[]
        {
            15,
            15,
            15,
            15
        };
        string fileName = "testMultipleFloatScorers";
        using (Org.Apache.Lucene.Store.Directory dir = newDirectory.Get())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(Concat(vec0, vec1, vec2), 0, vec0.Length * sizeof(float) * 3);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                var vectorValues = FloatVectorValues(4, 3, @in, EUCLIDEAN);
                var ss = flatVectorsScorer.GetRandomVectorScorerSupplier(EUCLIDEAN, vectorValues);
                var scorerAgainstOrd0 = ss.Scorer(0);
                var firstScore = scorerAgainstOrd0.Score(1);
                var scorerAgainstOrd2 = ss.Scorer(2);
                var scoreAgain = scorerAgainstOrd0.Score(1);
                AssertThat(scoreAgain, EqualTo(firstScore));
            }
        }
    }

    public virtual void TestCheckByteDimensions()
    {
        byte[] vec0 = new byte[4];
        string fileName = "testCheckByteDimensions";
        using (Org.Apache.Lucene.Store.Directory dir = newDirectory.Get())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(vec0, 0, vec0.Length);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                foreach (var sim in List.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
                {
                    var vectorValues = ByteVectorValues(4, 1, @in, sim);
                    ExpectThrows(typeof(ArgumentException), (() => flatVectorsScorer.GetRandomVectorScorer(sim, vectorValues, new byte[5])));
                }
            }
        }
    }

    public virtual void TestCheckFloatDimensions()
    {
        float[] vec0 = new float[4];
        string fileName = "testCheckFloatDimensions";
        using (Org.Apache.Lucene.Store.Directory dir = newDirectory.Get())
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(Concat(vec0), 0, vec0.Length * sizeof(float));
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                foreach (var sim in List.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
                {
                    var vectorValues = FloatVectorValues(4, 1, @in, sim);
                    ExpectThrows(typeof(ArgumentException), (() => flatVectorsScorer.GetRandomVectorScorer(sim, vectorValues, new float[5])));
                }
            }
        }
    }

    internal virtual RandomAccessVectorValues ByteVectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim)
    {
        return new OffHeapByteVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("byteValues", 0, @in.Length()), dims, flatVectorsScorer, sim);
    }

    internal virtual RandomAccessVectorValues FloatVectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim)
    {
        return new OffHeapFloatVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("floatValues", 0, @in.Length()), dims * sizeof(float), flatVectorsScorer, sim);
    }

    /// <summary>
    /// Concatenates float arrays as byte[].
    /// </summary>
    public static byte[] Concat(params float[] arrays)
    {
        var bb = ByteBuffer.Allocate(4).Order(ByteOrder.LITTLE_ENDIAN);
        using (System.IO.MemoryStream baos = new System.IO.MemoryStream())
        {
            foreach (var fa in arrays)
            {
                foreach (var f in fa)
                {
                    bb.PutFloat(0, f);
                    baos.Write(bb.Array());
                }
            }

            return baos.ToByteArray();
        }
    }

    /// <summary>
    /// Concatenates byte arrays.
    /// </summary>
    public static byte[] Concat(params byte[] arrays)
    {
        using (System.IO.MemoryStream baos = new System.IO.MemoryStream())
        {
            foreach (var ba in arrays)
            {
                baos.Write(ba);
            }

            return baos.ToByteArray();
        }
    }

    public static void AssertThat<T>(T actual, Matcher<T> matcher)
    {
        MatcherAssert.AssertThat("", actual, matcher);
    }

    public interface ThrowingSupplier<T>
    {
        T Get();
    }
}