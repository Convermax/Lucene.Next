using static Lucene.Index.VectorSimilarityFunction;
using Lucene.Codecs.Lucene95;
using Lucene.Codecs.Lucene99;
using Lucene.Index;
using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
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
using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;
using Lucene.Tests.Store;

namespace Lucene.Codecs.Hnsw;
public class TestFlatVectorScorer : BaseVectorizationTestCase
{
    private static readonly AtomicInt32 count = new AtomicInt32();

    public static IEnumerable<object[]> ParametersFactory()
    {
        var scorers = ListUtils.Of(DefaultFlatVectorScorer.INSTANCE, new Lucene99ScalarQuantizedVectorScorer(new DefaultFlatVectorScorer()), FlatVectorScorerUtil.GetLucene99FlatVectorsScorer(), MaybePanamaOrNativeProvider().GetLucene99FlatVectorsScorer());
        var dirs = ListUtils.Of<Func<Lucene.Store.Directory>>((() => TestFlatVectorScorer.NewDirectory()), (() => new MMapDirectory(CreateTempDir(count.GetAndIncrement() + "-"))), (() => new MMapDirectory(CreateTempDir(count.GetAndIncrement() + "-"), 1024)));
        IList<object[]> objs = new List<object[]>();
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
    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestMultipleByteScorers(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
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
        using (Lucene.Store.Directory dir = newDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(Concat(vec0, vec1, vec2), 0, vec0.Length * 3);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                var vectorValues = ByteVectorValues(4, 3, @in, EUCLIDEAN, flatVectorsScorer);
                var ss = flatVectorsScorer.GetRandomVectorScorerSupplier(EUCLIDEAN, vectorValues);
                var scorerAgainstOrd0 = ss.Scorer();
                scorerAgainstOrd0.SetScoringOrdinal(0);
                var firstScore = scorerAgainstOrd0.Score(1);
                var scorerAgainstOrd2 = ss.Scorer();
                scorerAgainstOrd2.SetScoringOrdinal(2);
                var scoreAgain = scorerAgainstOrd0.Score(1);
                AssertThat(scoreAgain, EqualTo(firstScore));
            }
        }
    }

    // Tests that the creation of another scorer does not perturb previous scorers
    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestMultipleFloatScorers(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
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
        using (Lucene.Store.Directory dir = newDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(Concat(vec0, vec1, vec2), 0, vec0.Length * sizeof(float) * 3);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                var vectorValues = FloatVectorValues(4, 3, @in, EUCLIDEAN, flatVectorsScorer);
                var ss = flatVectorsScorer.GetRandomVectorScorerSupplier(EUCLIDEAN, vectorValues);
                var scorerAgainstOrd0 = ss.Scorer();
                scorerAgainstOrd0.SetScoringOrdinal(0);
                var firstScore = scorerAgainstOrd0.Score(1);
                var scorerAgainstOrd2 = ss.Scorer();
                scorerAgainstOrd2.SetScoringOrdinal(2);
                var scoreAgain = scorerAgainstOrd0.Score(1);
                AssertThat(scoreAgain, EqualTo(firstScore));
            }
        }
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestCheckByteDimensions(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
    {
        byte[] vec0 = new byte[4];
        string fileName = "testCheckByteDimensions";
        using (Lucene.Store.Directory dir = newDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(vec0, 0, vec0.Length);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                foreach (var sim in ListUtils.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
                {
                    var vectorValues = ByteVectorValues(4, 1, @in, sim, flatVectorsScorer);
                    ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => flatVectorsScorer.GetRandomVectorScorer(sim, vectorValues, new byte[5])));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestCheckFloatDimensions(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
    {
        float[] vec0 = new float[4];
        string fileName = "testCheckFloatDimensions";
        using (Lucene.Store.Directory dir = newDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                @out.WriteBytes(Concat(vec0), 0, vec0.Length * sizeof(float));
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                foreach (var sim in ListUtils.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
                {
                    var vectorValues = FloatVectorValues(4, 1, @in, sim, flatVectorsScorer);
                    ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => flatVectorsScorer.GetRandomVectorScorer(sim, vectorValues, new float[5])));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestBulkScorerBytes(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
    {
        int dims = Random().NextInt(1, 1024);
        int size = Random().NextInt(2, 255);
        string fileName = "testBulkScorerBytes";
        using (Lucene.Store.Directory dir = newDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                for (int i = 0; i < size; i++)
                {
                    byte[] ba = RandomByteVector(dims);
                    @out.WriteBytes(ba, 0, ba.Length);
                }
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                if (Asserts.Enabled && !(@in.Length() == (long)(dims) * size * sizeof(byte)))
                    throw new InvalidOperationException("@in.Length()==(long)(dims)*size*sizeof(byte)");
                foreach (var sim in ListUtils.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
                {
                    var values = ByteVectorValues(dims, size, @in, sim, flatVectorsScorer);
                    AssertBulkEqualsNonBulk(values, sim, flatVectorsScorer);
                    AssertBulkEqualsNonBulkSupplier(values, sim, flatVectorsScorer);
                    AssertScoresAgainstDefaultFlatScorer(values, sim, flatVectorsScorer);
                }
            }
        }
    }

    // TODO: incredibly slow
    [Theory(Skip = "Nightly")]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestBulkScorerFloats(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
    {
        int dims = Random().NextInt(1, 1024);
        int size = Random().NextInt(2, 255);
        string fileName = "testBulkScorerFloats";
        using (Lucene.Store.Directory dir = newDirectory())
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                for (int i = 0; i < size; i++)
                {
                    byte[] ba = Concat(RandomFloatVector(dims));
                    @out.WriteBytes(ba, 0, ba.Length);
                }
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                if (Asserts.Enabled && !(@in.Length() == (long)(dims) * size * sizeof(float)))
                    throw new InvalidOperationException("@in.Length()==(long)(dims)*size*sizeof(float)");
                foreach (var sim in ListUtils.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
                {
                    var values = FloatVectorValues(dims, size, @in, sim, flatVectorsScorer);
                    AssertBulkEqualsNonBulk(values, sim, flatVectorsScorer);
                    AssertBulkEqualsNonBulkSupplier(values, sim, flatVectorsScorer);
                    AssertScoresAgainstDefaultFlatScorer(values, sim, flatVectorsScorer);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(ParametersFactory))]
    public virtual void TestOnHeapBulkScorerFloats(FlatVectorsScorer flatVectorsScorer, Func<Lucene.Store.Directory> newDirectory)
    {
        int dims = Random().NextInt(1, 1024);
        int size = Random().NextInt(2, 255);
        IList<float[]> vectors = new List<float[]>();
        for (int i = 0; i < size; i++)
        {
            vectors.Add(RandomFloatVector(dims));
        }

        var values = Lucene.Index.FloatVectorValues.FromFloats(vectors, dims);
        foreach (var sim in ListUtils.Of(COSINE, DOT_PRODUCT, EUCLIDEAN, MAXIMUM_INNER_PRODUCT))
        {
            AssertBulkEqualsNonBulk(values, sim, flatVectorsScorer);
            AssertBulkEqualsNonBulkSupplier(values, sim, flatVectorsScorer);
            AssertScoresAgainstDefaultFlatScorer(values, sim, flatVectorsScorer);
        }
    }

    internal virtual void AssertBulkEqualsNonBulk(KnnVectorValues values, VectorSimilarityFunction sim, FlatVectorsScorer flatVectorsScorer)
    {
        int dims = values.Dimension();
        int size = values.Size();
        float delta = 1E-3F * size;
        var scorer = values.GetEncoding() == VectorEncoding.BYTE ? flatVectorsScorer.GetRandomVectorScorer(sim, values, RandomByteVector(dims)) : flatVectorsScorer.GetRandomVectorScorer(sim, values, RandomFloatVector(dims));
        int[] indices = RandomIndices(size);
        float[] expectedScores = new float[size];
        float expectedMaxScore = Float.NEGATIVE_INFINITY;
        for (int i = 0; i < size; i++)
        {
            expectedScores[i] = scorer.Score(indices[i]);
            expectedMaxScore = Math.Max(expectedMaxScore, expectedScores[i]);
        }

        float[] bulkScores = new float[size];
        AssertEquals(expectedMaxScore, scorer.BulkScore(indices, bulkScores, size), 0.001);
        AssertArrayEquals(expectedScores, bulkScores, delta);
        AssertNoScoreBeyondNumNodes(scorer, size);
    }

    // score through the supplier/updatableScorer interface
    internal virtual void AssertBulkEqualsNonBulkSupplier(KnnVectorValues values, VectorSimilarityFunction sim, FlatVectorsScorer flatVectorsScorer)
    {
        int size = values.Size();
        float delta = 1E-3F * size;
        var supplier = flatVectorsScorer.GetRandomVectorScorerSupplier(sim, values);
        foreach (var ss in ListUtils.Of(supplier, supplier.Copy()))
        {
            var updatableScorer = ss.Scorer();
            var targetNode = Random().NextInt(size);
            updatableScorer.SetScoringOrdinal(targetNode);
            int[] indices = RandomIndices(size);
            float[] expectedScores = new float[size];
            for (int i = 0; i < size; i++)
            {
                expectedScores[i] = updatableScorer.Score(indices[i]);
            }

            float[] bulkScores = new float[size];
            updatableScorer.BulkScore(indices, bulkScores, size);
            AssertArrayEquals(expectedScores, bulkScores, delta);
            AssertNoScoreBeyondNumNodes(updatableScorer, size);
        }
    }

    // asserts scores against the default scorer.
    internal virtual void AssertScoresAgainstDefaultFlatScorer(KnnVectorValues values, VectorSimilarityFunction sim, FlatVectorsScorer flatVectorsScorer)
    {
        int size = values.Size();
        float delta = 1E-3F * size;
        var targetNode = Random().NextInt(size);
        int[] indices = RandomIndices(size);
        var defaultScorer = DefaultFlatVectorScorer.INSTANCE.GetRandomVectorScorerSupplier(sim, values).Scorer();
        defaultScorer.SetScoringOrdinal(targetNode);
        float[] expectedScores = new float[size];
        float expectedMaxScore = Float.NEGATIVE_INFINITY;
        for (int i = 0; i < size; i++)
        {
            expectedScores[i] = defaultScorer.Score(indices[i]);
            expectedMaxScore = Math.Max(expectedMaxScore, expectedScores[i]);
        }

        var supplier = flatVectorsScorer.GetRandomVectorScorerSupplier(sim, values);
        foreach (var ss in ListUtils.Of(supplier, supplier.Copy()))
        {
            var updatableScorer = ss.Scorer();
            updatableScorer.SetScoringOrdinal(targetNode);
            float[] bulkScores = new float[size];
            AssertEquals(expectedMaxScore, updatableScorer.BulkScore(indices, bulkScores, size), 0.001);
            AssertArrayEquals(expectedScores, bulkScores, delta);
        }
    }

    internal virtual void AssertNoScoreBeyondNumNodes(RandomVectorScorer scorer, int maxSize)
    {
        int numNodes = Random().NextInt(0, maxSize);
        int[] indices = new int[numNodes + 1];
        float[] bulkScores = new float[numNodes + 1];
        bulkScores[bulkScores.Length - 1] = Float.NaN;
        scorer.BulkScore(indices, bulkScores, numNodes);
        AssertEquals(Float.NaN, bulkScores[bulkScores.Length - 1], 0.0F);
    }

    internal virtual byte[] RandomByteVector(int dims)
    {
        byte[] ba = new byte[dims];
        Random().NextBytes(ba);
        return ba;
    }

    internal virtual float[] RandomFloatVector(int dims)
    {
        float[] fa = new float[dims];
        for (int i = 0; i < dims; ++i)
        {
            fa[i] = Random().NextFloat();
        }

        return fa;
    }

    internal virtual ByteVectorValues ByteVectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim, FlatVectorsScorer flatVectorsScorer)
    {
        return new OffHeapByteVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("byteValues", 0, @in.Length()), dims, flatVectorsScorer, sim);
    }

    internal virtual FloatVectorValues FloatVectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim, FlatVectorsScorer flatVectorsScorer)
    {
        return new OffHeapFloatVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("floatValues", 0, @in.Length()), dims * sizeof(float), flatVectorsScorer, sim);
    }

    /// <summary>
    /// Concatenates float arrays as byte[].
    /// </summary>
    public static byte[] Concat(params float[][] arrays)
    {
        var bb = Special.ByteBuffer.Allocate(4).Order(ByteOrder.LittleEndian);
        using (System.IO.MemoryStream baos = new System.IO.MemoryStream())
        {
            foreach (var fa in arrays)
            {
                foreach (var f in fa)
                {
                    bb.PutFloat(0, f);
                    baos.Write(bb.Array);
                }
            }

            return baos.ToArray();
        }
    }

    /// <summary>
    /// Concatenates byte arrays.
    /// </summary>
    public static byte[] Concat(params byte[][] arrays)
    {
        using (System.IO.MemoryStream baos = new System.IO.MemoryStream())
        {
            foreach (var ba in arrays)
            {
                baos.Write(ba);
            }

            return baos.ToArray();
        }
    }

    /// <summary>
    /// Returns an int[] of the given size with valued from 0 to size shuffled.
    /// </summary>
    public static int[] RandomIndices(int size)
    {
        IList<int> list = IntStream.Range(0, size).Boxed().Collect(Collectors.ToList<int>());
        Collections.Shuffle(list, Random());
        return list.Stream().MapToInt(((i) => i)).ToArray();
    }

    public static void AssertThat<T>(T actual, Matcher<T> matcher)
    {
        MatcherAssert.AssertThat("", actual, matcher);
    }
}
