using System.Globalization;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util.Hnsw;

namespace Lucene.Internal.Vectorization;

public class TestVectorScorer : LuceneTestCase
{
    private static readonly double Delta = 1E-5;
    internal static readonly IFlatVectorsScorer DefaultScorer = DefaultFlatVectorScorer.Instance;
    internal static readonly IFlatVectorsScorer MemsegScorer = VectorizationProvider.Lookup(true).Lucene99FlatVectorsScorer;
    public TestVectorScorer()
    {
        AssumeTrue("Test only works when the Memory segment scorer is present.", MemsegScorer.GetType() != DefaultScorer.GetType());
    }

    public virtual void TestSimpleScorer()
    {
        TestSimpleScorerImpl(MMapDirectory.DefaultMaxChunkSize);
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
        using (Directory dir = new MMapDirectory(CreateTempDir("testSimpleScorer"), maxChunkSize))
        {
            foreach (int dims in ListUtils.Of(31, 32, 33))
            {
                // dimensions that, in some scenarios, cross the mmap chunk sizes
                byte[][] vectors = new byte[2][];
                string fileName = "bar-" + dims;
                using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.Default))
                {
                    vectors[0] = new byte[dims];
                    vectors[1] = new byte[dims];
                    for (int i = 0; i < dims; i++)
                    {
                        vectors[0][i] = (byte)i;
                        vectors[1][i] = (byte)(dims - i);
                    }

                    byte[] bytes = Concat(vectors[0], vectors[1]);
                    @out.WriteBytes(bytes, 0, bytes.Length);
                }

                using (IndexInput @in = dir.OpenInput(fileName, IOContext.Default))
                {
                    foreach (var sim in ListUtils.Of(VectorSimilarityFunction.Cosine, VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.MaximumInnerProduct))
                    {
                        var vectorValues = VectorValues(dims, 2, @in, sim);
                        foreach (var ords in ListUtils.Of(ListUtils.Of(0, 1), ListUtils.Of(1, 0)))
                        {
                            int idx0 = ords[0];
                            int idx1 = ords[1];
                            // getRandomVectorScorerSupplier
                            var scorer1 = DefaultScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                            var scorer1idx0 = scorer1.GetScorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            float expected = scorer1idx0.Score(idx1);
                            var scorer2 = MemsegScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                            scorer1idx0 = scorer2.GetScorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            AssertEquals(scorer1idx0.Score(idx1), expected, Delta);
                            // getRandomVectorScorer
                            var scorer3 = DefaultScorer.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                            AssertEquals(scorer3.Score(idx1), expected, Delta);
                            var scorer4 = MemsegScorer.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                            AssertEquals(scorer4.Score(idx1), expected, Delta);
                        }
                    }
                }
            }
        }
    }

    public virtual void TestRandomScorer()
    {
        TestRandomScorerImpl(MMapDirectory.DefaultMaxChunkSize, ByteArrayRandomFunc);
    }

    public virtual void TestRandomScorerMax()
    {
        TestRandomScorerImpl(MMapDirectory.DefaultMaxChunkSize, ByteArrayMaxFunc);
    }

    public virtual void TestRandomScorerMin()
    {
        TestRandomScorerImpl(MMapDirectory.DefaultMaxChunkSize, ByteArrayMinFunc);
    }

    public virtual void TestRandomSmallChunkSize()
    {
        long maxChunkSize = RandomLongBetween(32, 128);
        TestRandomScorerImpl(maxChunkSize, ByteArrayRandomFunc);
    }

    internal virtual void TestRandomScorerImpl(long maxChunkSize, Func<int, byte[]> byteArraySupplier)
    {
        using (Directory dir = new MMapDirectory(CreateTempDir("testRandomScorer"), maxChunkSize))
        {
            int dims = RandomIntBetween(1, 4096);
            int size = RandomIntBetween(2, 100);
            byte[][] vectors = new byte[size][];
            string fileName = "foo-" + dims;
            using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.Default))
            {
                for (int i = 0; i < size; i++)
                {
                    var vec = byteArraySupplier.Apply(dims);
                    @out.WriteBytes(vec, 0, vec.Length);
                    vectors[i] = vec;
                }
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.Default))
            {
                for (int times = 0; times < Times; times++)
                {
                    foreach (var sim in ListUtils.Of(VectorSimilarityFunction.Cosine, VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.MaximumInnerProduct))
                    {
                        var vectorValues = VectorValues(dims, size, @in, sim);
                        int idx0 = RandomIntBetween(0, size - 1);
                        // may be the same as idx0 - which is ok.
                        int idx1 = RandomIntBetween(0, size - 1);
                        // getRandomVectorScorerSupplier
                        var scorer1 = DefaultScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                        var scorer1idx0 = scorer1.GetScorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        float expected = scorer1idx0.Score(idx1);
                        var scorer2 = MemsegScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                        scorer1idx0 = scorer2.GetScorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        AssertEquals(scorer1idx0.Score(idx1), expected, Delta);
                        // getRandomVectorScorer
                        var scorer3 = DefaultScorer.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer3.Score(idx1), expected, Delta);
                        var scorer4 = MemsegScorer.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer4.Score(idx1), expected, Delta);
                    }
                }
            }
        }
    }

    public virtual void TestRandomSliceSmall()
    {
        TestRandomSliceImpl(30, 64, 1, ByteArrayRandomFunc);
    }

    public virtual void TestRandomSlice()
    {
        int dims = RandomIntBetween(1, 4096);
        long maxChunkSize = RandomLongBetween(32, 128);
        int initialOffset = RandomIntBetween(1, 129);
        TestRandomSliceImpl(dims, maxChunkSize, initialOffset, ByteArrayRandomFunc);
    }

    // Tests with a slice that has a non-zero initial offset
    internal virtual void TestRandomSliceImpl(int dims, long maxChunkSize, int initialOffset, Func<int, byte[]> byteArraySupplier)
    {
        using (Directory dir = new MMapDirectory(CreateTempDir("testRandomSliceImpl"), maxChunkSize))
        {
            int size = RandomIntBetween(2, 100);
            byte[][] vectors = new byte[size][];
            string fileName = "baz-" + dims;
            using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.Default))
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

            using (var outer = dir.OpenInput(fileName, IOContext.Default))
            using (var @in = outer.Slice("slice", initialOffset, outer.Length - initialOffset))
            {
                for (int times = 0; times < Times; times++)
                {
                    foreach (var sim in ListUtils.Of(VectorSimilarityFunction.Cosine, VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.MaximumInnerProduct))
                    {
                        var vectorValues = VectorValues(dims, size, @in, sim);
                        int idx0 = RandomIntBetween(0, size - 1);
                        // may be the same as idx0 - which is ok.
                        int idx1 = RandomIntBetween(0, size - 1);
                        // getRandomVectorScorerSupplier
                        var scorer1 = DefaultScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                        var scorer1idx0 = scorer1.GetScorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        float expected = scorer1idx0.Score(idx1);
                        var scorer2 = MemsegScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                        scorer1idx0 = scorer2.GetScorer();
                        scorer1idx0.SetScoringOrdinal(idx0);
                        AssertEquals(scorer1idx0.Score(idx1), expected, Delta);
                        // getRandomVectorScorer
                        var scorer3 = DefaultScorer.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer3.Score(idx1), expected, Delta);
                        var scorer4 = MemsegScorer.GetRandomVectorScorer(sim, vectorValues, vectors[idx0]);
                        AssertEquals(scorer4.Score(idx1), expected, Delta);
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
        IntStream.Range(0, dims).ForEach((i) => vec1[i] = 1);
        IntStream.Range(0, dims).ForEach((i) => vec2[i] = 2);
        using (Directory dir = new MMapDirectory(CreateTempDir("testRace"), maxChunkSize))
        {
            string fileName = "biz-" + dims;
            using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.Default))
            {
                byte[] bytes = Concat(vec1, vec1, vec2, vec2);
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.Default))
            {
                foreach (var sim in ListUtils.Of(VectorSimilarityFunction.Cosine, VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.MaximumInnerProduct))
                {
                    var vectorValues = VectorValues(dims, 4, @in, sim);
                    var scoreSupplier = DefaultScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                    var scorer1 = scoreSupplier.GetScorer();
                    scorer1.SetScoringOrdinal(0);
                    var expectedScore1 = scorer1.Score(1);
                    scorer1.SetScoringOrdinal(2);
                    var expectedScore2 = scorer1.Score(3);
                    var scorer = MemsegScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                    var tasks = ListUtils.Of<Func<Optional<Exception>>>(new AssertingScoreCallable(scorer.Copy().GetScorer(), 0, 1, expectedScore1).Call, new AssertingScoreCallable(scorer.Copy().GetScorer(), 2, 3, expectedScore2).Call);
                    var executor = TestTaskSchedulers.CreateLimited(2);
                    var results = tasks.Select(t => Task.Factory.StartNew(t, CancellationToken.None, TaskCreationOptions.DenyChildAttach, executor)).ToList();
                    Task.WhenAll(results).GetAwaiter().GetResult();
                    AssertEquals(results.Count(v => !v.IsCompleted), 0);
                    foreach (var res in results)
                    {
                        var val = res.GetAwaiter().GetResult();
                        AssertTrue("Unexpected exception" + val, val.IsEmpty());
                    }
                }
            }
        }
    }

    // A callable that scores the given ord and scorer and asserts the expected result.
    record AssertingScoreCallable(IUpdateableRandomVectorScorer Scorer, int Target, int Ord, float ExpectedScore)
    {
        public virtual Optional<Exception> Call()
        {
            Scorer.SetScoringOrdinal(Target);
            try
            {
                for (int i = 0; i < 100; i++)
                {
                    AssertEquals(Scorer.Score(Ord), ExpectedScore, Delta);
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
        using (Directory dir = new MMapDirectory(CreateTempDir("testLarge")))
        {
            int dims = 8192;
            int size = 262500;
            string fileName = "large-" + dims;
            using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.Default))
            {
                for (int i = 0; i < size; i++)
                {
                    var vec = Vector(i, dims);
                    @out.WriteBytes(vec, 0, vec.Length);
                }
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.Default))
            {
                if (Asserts.Enabled && !(@in.Length > int.MaxValue))
                    throw new InvalidOperationException("@in.Length()>int.MaxValue");
                for (int times = 0; times < Times; times++)
                {
                    foreach (var sim in ListUtils.Of(VectorSimilarityFunction.Cosine, VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.MaximumInnerProduct))
                    {
                        var vectorValues = VectorValues(dims, size, @in, sim);
                        int ord1 = RandomIntBetween(0, size - 1);
                        int ord2 = size - 1;
                        foreach (var ords in ListUtils.Of(ListUtils.Of(ord1, ord2), ListUtils.Of(ord2, ord1)))
                        {
                            int idx0 = ords.First();
                            int idx1 = ords.Last();
                            // getRandomVectorScorerSupplier
                            var scorer1 = DefaultScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                            var scorer1idx0 = scorer1.GetScorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            float expected = scorer1idx0.Score(idx1);
                            var scorer2 = MemsegScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                            scorer1idx0 = scorer2.GetScorer();
                            scorer1idx0.SetScoringOrdinal(idx0);
                            AssertEquals(scorer1idx0.Score(idx1), expected, Delta);
                            // getRandomVectorScorer
                            var query = Vector(idx0, dims);
                            var scorer3 = DefaultScorer.GetRandomVectorScorer(sim, vectorValues, query);
                            AssertEquals(scorer3.Score(idx1), expected, Delta);
                            var scorer4 = MemsegScorer.GetRandomVectorScorer(sim, vectorValues, query);
                            AssertEquals(scorer4.Score(idx1), expected, Delta);
                        }
                    }
                }
            }
        }
    }

    // Tests that the FlatVectorsScorer handles float vectors correctly.
    public virtual void TestWithFloatValues()
    {
        using (Directory dir = new MMapDirectory(CreateTempDir("testWithFloatValues")))
        {
            string fileName = "floatvalues";
            using (IndexOutput @out = dir.CreateOutput(fileName, IOContext.Default))
            {
                // single vector, with one dimension
                var vec = FloatToByteArray(1F);
                @out.WriteBytes(vec, 0, vec.Length);
            }

            using (IndexInput @in = dir.OpenInput(fileName, IOContext.Default))
            {
                for (int times = 0; times < Times; times++)
                {
                    foreach (var sim in ListUtils.Of(VectorSimilarityFunction.Cosine, VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.MaximumInnerProduct))
                    {
                        var vectorValues = FloatVectorValues(1, 1, @in, sim);
                        if (Asserts.Enabled && !(vectorValues.Encoding.ByteSize == 4))
                            throw new InvalidOperationException("vectorValues.GetEncoding().byteSize==4");
                        var supplier1 = DefaultScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                        var supplier2 = MemsegScorer.GetRandomVectorScorerSupplier(sim, vectorValues);
                        // these assertion assumes that the supplier and scorer's toString will have float
                        // in it, since it's based on float vectors.
                        AssertTrue(supplier1.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(supplier2.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(supplier1.GetScorer().ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(supplier2.GetScorer().ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        var scorer1idx0 = supplier1.GetScorer();
                        scorer1idx0.SetScoringOrdinal(0);
                        float expected = scorer1idx0.Score(0);
                        scorer1idx0 = supplier2.GetScorer();
                        scorer1idx0.SetScoringOrdinal(0);
                        AssertEquals(scorer1idx0.Score(0), expected, Delta);
                        var scorer1 = DefaultScorer.GetRandomVectorScorer(sim, vectorValues, new float[] { 1F });
                        var scorer2 = MemsegScorer.GetRandomVectorScorer(sim, vectorValues, new float[] { 1F });
                        AssertTrue(scorer1.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        AssertTrue(scorer2.ToString().ToLowerCase(CultureInfo.InvariantCulture).Contains("float"));
                        expected = scorer1.Score(0);
                        AssertEquals(scorer2.Score(0), expected, Delta);
                        ExpectThrows<Exception>(typeof(Exception), () => DefaultScorer.GetRandomVectorScorer(sim, vectorValues, new byte[] { 1 }));
                        ExpectThrows<Exception>(typeof(Exception), () => MemsegScorer.GetRandomVectorScorer(sim, vectorValues, new byte[] { 1 }));
                    }
                }
            }
        }
    }

    internal virtual KnnVectorValues VectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim)
    {
        return new OffHeapByteVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("byteValues", 0, @in.Length), dims, MemsegScorer, sim);
    }

    internal virtual KnnVectorValues FloatVectorValues(int dims, int size, IndexInput @in, VectorSimilarityFunction sim)
    {
        return new OffHeapFloatVectorValues.DenseOffHeapVectorValues(dims, size, @in.Slice("floatValues", 0, @in.Length), dims, MemsegScorer, sim);
    }

    // creates the vector based on the given ordinal, which is reproducible given the ord and dims
    internal static byte[] Vector(int ord, int dims)
    {
        var random = new Random(Objects.Hash(ord, dims));
        byte[] ba = new byte[dims];
        for (int i = 0; i < dims; i++)
        {
            ba[i] = (byte)RandomNumbers.RandomIntBetween(random, sbyte.MinValue, sbyte.MaxValue);
        }

        return ba;
    }

    /// <summary>
    /// Concatenates byte arrays.
    /// </summary>
    internal static byte[] Concat(params byte[][] arrays)
    {
        using (MemoryStream baos = new MemoryStream())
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
        return ByteBuffer.Allocate(4).Order(ByteOrder.LittleEndian).PutFloat(value).Array;
    }

    internal new static int RandomIntBetween(int minInclusive, int maxInclusive)
    {
        return RandomNumbers.RandomIntBetween(Random(), minInclusive, maxInclusive);
    }

    internal new static long RandomLongBetween(long minInclusive, long maxInclusive)
    {
        return RandomNumbers.RandomLongBetween(Random(), minInclusive, maxInclusive);
    }

    private static readonly Func<int, byte[]> ByteArrayRandomFunc = (size) =>
    {
        byte[] ba = new byte[size];
        for (int i = 0; i < size; i++)
        {
            ba[i] = (byte)Random().NextInt();
        }

        return ba;
    };
    private static readonly Func<int, byte[]> ByteArrayMaxFunc = (size) =>
    {
        byte[] ba = new byte[size];
        Arrays.Fill(ba, (byte)sbyte.MaxValue);
        return ba;
    };
    private static readonly Func<int, byte[]> ByteArrayMinFunc = (size) =>
    {
        byte[] ba = new byte[size];
        Arrays.Fill(ba, unchecked((byte)sbyte.MinValue));
        return ba;
    };
    // a loop iteration times
    private static readonly int Times = 100;
}
