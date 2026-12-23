using static Lucene.Index.VectorSimilarityFunction;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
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
using System.Globalization;

namespace Lucene.Internal.Vectorization;
public class TestVectorScorer : LuceneTestCase
{
    private static readonly double DELTA = 1E-5;
    internal static readonly FlatVectorsScorer DEFAULT_SCORER = DefaultFlatVectorScorer.INSTANCE;
    internal static readonly FlatVectorsScorer MEMSEG_SCORER = VectorizationProvider.Lookup(true).GetLucene99FlatVectorsScorer();
    public TestVectorScorer()
    {
        AssumeTrue("Test only works when the Memory segment scorer is present.", MEMSEG_SCORER.GetType() != DEFAULT_SCORER.GetType());
    }

    public virtual void TestSimpleScorer()
    {
        TestSimpleScorerImpl(MMapDirectory.DEFAULT_MAX_CHUNK_SIZE);
    }

    public virtual void TestSimpleScorerSmallChunkSize()
    {
        long maxChunkSize = Random().NextLong(4, 16);
        TestSimpleScorerImpl(maxChunkSize);
    }

    public virtual void TestSimpleScorerMedChunkSize()
    {
        // a chunk size where in some vectors will be copied on-heap, while others remain off-heap
        TestSimpleScorerImpl(64);
    }

    internal virtual void TestSimpleScorerImpl(long maxChunkSize)
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testSimpleScorer"), maxChunkSize))
        {
            foreach (int dims in ListUtils.Of(31, 32, 33))
            {
                // dimensions that, in some scenarios, cross the mmap chunk sizes
                byte[][] vectors = new byte[2][];
                string fileName = "bar-" + dims;
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
                {
                    vectors[0] = new byte[dims];
                    vectors[1] = new byte[dims];
                    for (int i = 0; i < dims; i++)
                    {
                        vectors[0][i] = (byte)(i);
                        vectors[1][i] = (byte)((dims - i));
                    }

                    byte[] bytes = Concat(vectors[0], vectors[1]);
                    @out.WriteBytes(bytes, 0, bytes.Length);
                }

                using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
                {
                    foreach (var sim in ListUtils.Of(COSINE, EUCLIDEAN, DOT_PRODUCT, MAXIMUM_INNER_PRODUCT))
                    {
                        var vectorValues = VectorValues(dims, 2, @in, sim);
                        foreach (var ords in ListUtils.Of(ListUtils.Of(0, 1), ListUtils.Of(1, 0)))
                        {
                            int idx0 = ords[0];
                            int idx1 = ords[1];
                            // getRandomVectorScorerSupplier
                            var scorer1 = DEFAULT_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                            var scorer1idx0 = scorer1.Scorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            float expected = scorer1idx0.Score(idx1);
                            var scorer2 = MEMSEG_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                            scorer1idx0 = scorer2.Scorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            AssertEquals(scorer1idx0.Score(idx1), expected, DELTA);
                            // getRandomVectorScorer
                            var scorer3 = DEFAULT_SCORER.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                            AssertEquals(scorer3.Score(idx1), expected, DELTA);
                            var scorer4 = MEMSEG_SCORER.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                            AssertEquals(scorer4.Score(idx1), expected, DELTA);
                        }
                    }
                }
            }
        }
    }

    public virtual void TestRandomScorer()
    {
        TestRandomScorerImpl(MMapDirectory.DEFAULT_MAX_CHUNK_SIZE, BYTE_ARRAY_RANDOM_FUNC);
    }

    public virtual void TestRandomScorerMax()
    {
        TestRandomScorerImpl(MMapDirectory.DEFAULT_MAX_CHUNK_SIZE, BYTE_ARRAY_MAX_FUNC);
    }

    public virtual void TestRandomScorerMin()
    {
        TestRandomScorerImpl(MMapDirectory.DEFAULT_MAX_CHUNK_SIZE, BYTE_ARRAY_MIN_FUNC);
    }

    public virtual void TestRandomSmallChunkSize()
    {
        long maxChunkSize = RandomLongBetween(32, 128);
        TestRandomScorerImpl(maxChunkSize, BYTE_ARRAY_RANDOM_FUNC);
    }

    internal virtual void TestRandomScorerImpl(long maxChunkSize, Func<int, byte[]> byteArraySupplier)
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testRandomScorer"), maxChunkSize))
        {
            int dims = RandomIntBetween(1, 4096);
            int size = RandomIntBetween(2, 100);
            byte[][] vectors = new byte[size][];
            string fileName = "foo-" + dims;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                for (int i = 0; i < size; i++)
                {
                    var vec = byteArraySupplier.Apply(dims);
                    @out.WriteBytes(vec, 0, vec.Length);
                    vectors[i] = vec;
                }
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                for (int times = 0; times < TIMES; times++)
                {
                    foreach (var sim in ListUtils.Of(COSINE, EUCLIDEAN, DOT_PRODUCT, MAXIMUM_INNER_PRODUCT))
                    {
                        var vectorValues = VectorValues(dims, size, @in, sim);
                        int idx0 = RandomIntBetween(0, size - 1);
                        // may be the same as idx0 - which is ok.
                        int idx1 = RandomIntBetween(0, size - 1);
                        // getRandomVectorScorerSupplier
                        var scorer1 = DEFAULT_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                        var scorer1idx0 = scorer1.Scorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        float expected = scorer1idx0.Score(idx1);
                        var scorer2 = MEMSEG_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                        scorer1idx0 = scorer2.Scorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        AssertEquals(scorer1idx0.Score(idx1), expected, DELTA);
                        // getRandomVectorScorer
                        var scorer3 = DEFAULT_SCORER.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer3.Score(idx1), expected, DELTA);
                        var scorer4 = MEMSEG_SCORER.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer4.Score(idx1), expected, DELTA);
                    }
                }
            }
        }
    }

    public virtual void TestRandomSliceSmall()
    {
        TestRandomSliceImpl(30, 64, 1, BYTE_ARRAY_RANDOM_FUNC);
    }

    public virtual void TestRandomSlice()
    {
        int dims = RandomIntBetween(1, 4096);
        long maxChunkSize = RandomLongBetween(32, 128);
        int initialOffset = RandomIntBetween(1, 129);
        TestRandomSliceImpl(dims, maxChunkSize, initialOffset, BYTE_ARRAY_RANDOM_FUNC);
    }

    // Tests with a slice that has a non-zero initial offset
    internal virtual void TestRandomSliceImpl(int dims, long maxChunkSize, int initialOffset, Func<int, byte[]> byteArraySupplier)
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testRandomSliceImpl"), maxChunkSize))
        {
            int size = RandomIntBetween(2, 100);
            byte[][] vectors = new byte[size][];
            string fileName = "baz-" + dims;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                byte[] ba = new byte[initialOffset];
                @out.WriteBytes(ba, 0, ba.Length);
                for (int i = 0; i < size; i++)
                {
                    var vec = byteArraySupplier.Apply(dims);
                    @out.WriteBytes(vec, 0, vec.Length);
                    vectors[i] = vec;
                }
            }

            using (var outer = dir.OpenInput(fileName, IOContext.DEFAULT))
            using (var @in = outer.Slice("slice", initialOffset, outer.Length() - initialOffset))
            {
                for (int times = 0; times < TIMES; times++)
                {
                    foreach (var sim in ListUtils.Of(COSINE, EUCLIDEAN, DOT_PRODUCT, MAXIMUM_INNER_PRODUCT))
                    {
                        var vectorValues = VectorValues(dims, size, @in, sim);
                        int idx0 = RandomIntBetween(0, size - 1);
                        // may be the same as idx0 - which is ok.
                        int idx1 = RandomIntBetween(0, size - 1);
                        // getRandomVectorScorerSupplier
                        var scorer1 = DEFAULT_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                        var scorer1idx0 = scorer1.Scorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        float expected = scorer1idx0.Score(idx1);
                        var scorer2 = MEMSEG_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                        scorer1idx0 = scorer2.Scorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        AssertEquals(scorer1idx0.Score(idx1), expected, DELTA);
                        // getRandomVectorScorer
                        var scorer3 = DEFAULT_SCORER.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer3.Score(idx1), expected, DELTA);
                        var scorer4 = MEMSEG_SCORER.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer4.Score(idx1), expected, DELTA);
                    }
                }
            }
        }
    }

    // Tests that copies in threads do not interfere with each other
    public virtual void TestCopiesAcrossThreads()
    {
        long maxChunkSize = 32;
        // dimensions that are larger than the chunk size, to force fallback
        int dims = 34;
        byte[] vec1 = new byte[dims];
        byte[] vec2 = new byte[dims];
        IntStream.Range(0, dims).ForEach(((i) => vec1[i] = 1));
        IntStream.Range(0, dims).ForEach(((i) => vec2[i] = 2));
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testRace"), maxChunkSize))
        {
            string fileName = "biz-" + dims;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                byte[] bytes = Concat(vec1, vec1, vec2, vec2);
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                foreach (var sim in ListUtils.Of(COSINE, EUCLIDEAN, DOT_PRODUCT, MAXIMUM_INNER_PRODUCT))
                {
                    var vectorValues = VectorValues(dims, 4, @in, sim);
                    var scoreSupplier = DEFAULT_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                    var scorer1 = scoreSupplier.Scorer();
                    scorer1.SetScoringOrdinal(0);
                    var expectedScore1 = scorer1.Score(1);
                    scorer1.SetScoringOrdinal(2);
                    var expectedScore2 = scorer1.Score(3);
                    var scorer = MEMSEG_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                    var tasks = ListUtils.Of<Func<Optional<Exception>>>(new AssertingScoreCallable(scorer.Copy().Scorer(), 0, 1, expectedScore1).Call, new AssertingScoreCallable(scorer.Copy().Scorer(), 2, 3, expectedScore2).Call);
                    var executor = Executors.NewFixedThreadPool(2, new NamedThreadFactory("copiesThreads"));
                    var results = executor.InvokeAll(tasks);
                    executor.Shutdown();
                    AssertTrue(executor.AwaitTermination(30, TimeUnit.SECONDS));
                    AssertEquals(results.Stream().Filter(v=>v.IsDone()).Count(), 0L);
                    foreach (var res in results)
                    {
                        AssertTrue("Unexpected exception" + res.Get(), res.Get().IsEmpty());
                    }
                }
            }
        }
    }

    // A callable that scores the given ord and scorer and asserts the expected result.
    record AssertingScoreCallable(UpdateableRandomVectorScorer scorer, int target, int ord, float expectedScore)
    {
        public virtual Optional<Exception> Call()
        {
            scorer.SetScoringOrdinal(target);
            try
            {
                for (int i = 0; i < 100; i++)
                {
                    AssertEquals(scorer.Score(ord), expectedScore, DELTA);
                }
            }
            catch (Exception t)
            {
                return Optional<Exception>.Of(t);
            }

            return Optional<Exception>.Empty();
        }
    }

    // Tests with a large amount of data (> 2GB), which ensures that data offsets do not overflow
    [Monster(value: "requires gigabytes of disk space")]
    public virtual void TestLarge()
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testLarge")))
        {
            int dims = 8192;
            int size = 262500;
            string fileName = "large-" + dims;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                for (int i = 0; i < size; i++)
                {
                    var vec = Vector(i, dims);
                    @out.WriteBytes(vec, 0, vec.Length);
                }
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                if (Asserts.Enabled && !(@in.Length() > int.MaxValue))
                    throw new InvalidOperationException("@in.Length()>int.MaxValue");
                for (int times = 0; times < TIMES; times++)
                {
                    foreach (var sim in ListUtils.Of(COSINE, EUCLIDEAN, DOT_PRODUCT, MAXIMUM_INNER_PRODUCT))
                    {
                        var vectorValues = VectorValues(dims, size, @in, sim);
                        int ord1 = RandomIntBetween(0, size - 1);
                        int ord2 = size - 1;
                        foreach (var ords in ListUtils.Of(ListUtils.Of(ord1, ord2), ListUtils.Of(ord2, ord1)))
                        {
                            int idx0 = ords.First();
                            int idx1 = ords.Last();
                            // getRandomVectorScorerSupplier
                            var scorer1 = DEFAULT_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                            var scorer1idx0 = scorer1.Scorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            float expected = scorer1idx0.Score(idx1);
                            var scorer2 = MEMSEG_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                            scorer1idx0 = scorer2.Scorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            AssertEquals(scorer1idx0.Score(idx1), expected, DELTA);
                            // getRandomVectorScorer
                            var query = Vector(idx0, dims);
                            var scorer3 = DEFAULT_SCORER.GetRandomVectorScorer(sim, vectorValues, query);
                            AssertEquals(scorer3.Score(idx1), expected, DELTA);
                            var scorer4 = MEMSEG_SCORER.GetRandomVectorScorer(sim, vectorValues, query);
                            AssertEquals(scorer4.Score(idx1), expected, DELTA);
                        }
                    }
                }
            }
        }
    }

    // Tests that the FlatVectorsScorer handles float vectors correctly.
    public virtual void TestWithFloatValues()
    {
        using (Lucene.Store.Directory dir = new MMapDirectory(CreateTempDir("testWithFloatValues")))
        {
            string fileName = "floatvalues";
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
            {
                // single vector, with one dimension
                var vec = FloatToByteArray(1F);
                @out.WriteBytes(vec, 0, vec.Length);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
            {
                for (int times = 0; times < TIMES; times++)
                {
                    foreach (var sim in ListUtils.Of(COSINE, EUCLIDEAN, DOT_PRODUCT, MAXIMUM_INNER_PRODUCT))
                    {
                        var vectorValues = FloatVectorValues(1, 1, @in, sim);
                        if (Asserts.Enabled && !(vectorValues.GetEncoding().ByteSize() == 4))
                            throw new InvalidOperationException("vectorValues.GetEncoding().byteSize==4");
                        var supplier1 = DEFAULT_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                        var supplier2 = MEMSEG_SCORER.GetRandomVectorScorerSupplier(sim, vectorValues);
                        // these assertion assumes that the supplier and scorer's toString will have float
                        // in it, since it's based on float vectors.
                        AssertTrue(supplier1.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(supplier2.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(supplier1.Scorer().ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(supplier2.Scorer().ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        var scorer1idx0 = supplier1.Scorer();
                        scorer1idx0.SetScoringOrdinal(0);
                        float expected = scorer1idx0.Score(0);
                        scorer1idx0 = supplier2.Scorer();
                        scorer1idx0.SetScoringOrdinal(0);
                        AssertEquals(scorer1idx0.Score(0), expected, DELTA);
                        var scorer1 = DEFAULT_SCORER.GetRandomVectorScorer(sim, vectorValues, new float[] { 1F });
                        var scorer2 = MEMSEG_SCORER.GetRandomVectorScorer(sim, vectorValues, new float[] { 1F });
                        AssertTrue(scorer1.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(scorer2.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        expected = scorer1.Score(0);
                        AssertEquals(scorer2.Score(0), expected, DELTA);
                        ExpectThrows<Exception>(typeof(Exception), (() => DEFAULT_SCORER.GetRandomVectorScorer(sim, vectorValues, new byte[] { 1 })));
                        ExpectThrows<Exception>(typeof(Exception), (() => MEMSEG_SCORER.GetRandomVectorScorer(sim, vectorValues, new byte[] { 1 })));
                    }
                }
            }
        }
    }

    internal virtual KnnVectorValues VectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim)
    {
        return new OffHeapByteVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("byteValues", 0, @in.Length()), dims, MEMSEG_SCORER, sim);
    }

    internal virtual KnnVectorValues FloatVectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim)
    {
        return new OffHeapFloatVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("floatValues", 0, @in.Length()), dims, MEMSEG_SCORER, sim);
    }

    // creates the vector based on the given ordinal, which is reproducible given the ord and dims
    internal static byte[] Vector(int ord, int dims)
    {
        var random = new Random(Objects.Hash(ord, dims));
        byte[] ba = new byte[dims];
        for (int i = 0; i < dims; i++)
        {
            ba[i] = (byte)(RandomNumbers.RandomIntBetween(random, sbyte.MinValue, sbyte.MaxValue));
        }

        return ba;
    }

    /// <summary>
    /// Concatenates byte arrays.
    /// </summary>
    internal static byte[] Concat(params byte[][] arrays)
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
    /// Converts a float value to a byte array.
    /// </summary>
    public static byte[] FloatToByteArray(float value)
    {
        return Special.ByteBuffer.Allocate(4).Order(ByteOrder.LittleEndian).PutFloat(value).Array;
    }

    internal static int RandomIntBetween(int minInclusive, int maxInclusive)
    {
        return RandomNumbers.RandomIntBetween(Random(), minInclusive, maxInclusive);
    }

    internal static long RandomLongBetween(long minInclusive, long maxInclusive)
    {
        return RandomNumbers.RandomLongBetween(Random(), minInclusive, maxInclusive);
    }

    private static readonly Func<int, byte[]> BYTE_ARRAY_RANDOM_FUNC = ((size) =>
    {
        byte[] ba = new byte[size];
        for (int i = 0; i < size; i++)
        {
            ba[i] = (byte)(Random().NextInt());
        }

        return ba;
    });
    private static readonly Func<int, byte[]> BYTE_ARRAY_MAX_FUNC = ((size) =>
    {
        byte[] ba = new byte[size];
        DummyArrays.Fill(ba, (byte)sbyte.MaxValue);
        return ba;
    });
    private static readonly Func<int, byte[]> BYTE_ARRAY_MIN_FUNC = ((size) =>
    {
        byte[] ba = new byte[size];
        DummyArrays.Fill(ba, unchecked((byte)sbyte.MinValue));
        return ba;
    });
    // a loop iteration times
    private static readonly int TIMES = 100;
}