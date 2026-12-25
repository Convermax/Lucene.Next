using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using static Lucene.Search.DocIdSetIterator;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Codecs.Lucene104;

public class TestLucene104HnswScalarQuantizedVectorsFormat : BaseKnnVectorsFormatTestCase
{
    private KnnVectorsFormat format;
    private ScalarEncoding encoding;
    private ExecutorService mergeExec;

    [Before]
    public override void SetUp()
    {
        var encodingValues = Enum.GetValues<ScalarEncoding>();
        encoding = encodingValues[Random().NextInt(encodingValues.Length)];
        // with 2 to 4 workers, merges of more than MergedRecordWriter.ChunkSize vectors quantize on
        // several workers
        int numMergeWorkers = 1;
        if (Random().NextBoolean())
        {
            numMergeWorkers = 2 + Random().NextInt(3);
            mergeExec = Executors.NewFixedThreadPool(numMergeWorkers, new NamedThreadFactory("merge-workers"));
        }

        format = new Lucene104HnswScalarQuantizedVectorsFormat(encoding, Lucene99HnswVectorsFormat.DefaultMaxConn, Lucene99HnswVectorsFormat.DefaultBeamWidth, numMergeWorkers, mergeExec);
        base.SetUp();
    }

    public override void TearDown()
    {
        if (mergeExec != null)
        {
            mergeExec.Shutdown();
            AssertTrue(mergeExec.AwaitTermination(1, TimeUnit.Minutes));
            mergeExec = null;
        }

        base.TearDown();
    }

    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(format);
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene104HnswScalarQuantizedVectorsFormat(name=Lucene104HnswScalarQuantizedVectorsFormat," + " maxConn=10, beamWidth=20, tinySegmentsThreshold=100," + " flatVectorFormat=Lucene104ScalarQuantizedVectorsFormat(name=Lucene104ScalarQuantizedVectorsFormat," + " encoding=UNSIGNED_BYTE," + " flatVectorScorer=Lucene104ScalarQuantizedVectorScorer(nonQuantizedDelegate={0}())," + " rawVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer={1}())))";
        var defaultScorer = String.Format(Locale.Root, expectedPattern, "DefaultFlatVectorScorer", "DefaultFlatVectorScorer");
        var memSegScorer = String.Format(Locale.Root, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer", "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public AnonymousFilterCodec(string name, Codec @delegate) : base(name, @delegate)
        {
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UnsignedByte, 10, 20, 1, null);
        }
    }

    /// <summary>
    /// A merge that builds a graph over an asymmetric encoding quantizes the merged vectors again for
    /// the query side of the merge scorer. For COSINE those vectors must be normalized first, like the
    /// index side was and like a search-time query is, so the merge scorer must score a pair exactly
    /// like the search-time scorer does for the same vector. The base test case only feeds unit
    /// vectors, for which the two agree by accident; this uses vectors that are not.
    /// </summary>
    public virtual void TestMergeCosineWithNonUnitVectors()
    {
        foreach (ScalarEncoding asymmetric in Enum.GetValues<ScalarEncoding>())
        {
            if (asymmetric.IsAsymmetric() == false)
            {
                continue;
            }
            // a threshold of 0 makes every merge build a graph, so the merge scorer is always requested
            KnnVectorsFormat graphFormat = new Lucene104HnswScalarQuantizedVectorsFormat(asymmetric, Lucene99HnswVectorsFormat.DefaultMaxConn, Lucene99HnswVectorsFormat.DefaultBeamWidth, 1, null, 0);
            IndexWriterConfig config = NewIndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(graphFormat)).SetMergePolicy(NewLogMergePolicy());
            int dim = Random().NextInt(8, 64);
            int numDocs = AtLeast(50);
            float[][] vectors = new float[numDocs][];
            using (Directory dir = NewDirectory())
            using (IndexWriter w = new IndexWriter(dir, config))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    float[] vector = RandomVector(dim);
                    // scale away from the unit sphere
                    float scale = Random().NextFloat(2F, 10F);
                    for (int j = 0; j < dim; j++)
                    {
                        vector[j] *= scale;
                    }

                    vectors[i] = vector;
                    Document doc = new Document();
                    doc.Add(new KnnFloatVectorField("f", vector, VectorSimilarityFunction.Cosine));
                    w.AddDocument(doc);
                    if (i == numDocs / 2)
                    {
                        w.Commit(); // two segments, so the merge has something to merge
                    }
                }

                w.Commit();
                w.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    SegmentReader segmentReader = (SegmentReader)FilterLeafReader.Unwrap(r);
                    FieldInfo fieldInfo = r.GetFieldInfos().FieldInfo("f");
                    IQuantizedVectorsReader quantizedReader = (IQuantizedVectorsReader)segmentReader.GetVectorReader().UnwrapReaderForField("f");
                    SegmentWriteState writeState = new SegmentWriteState(InfoStream.GetDefault(), dir, segmentReader.GetSegmentInfo().info, r.GetFieldInfos(), null, IOContext.Default);
                    KnnVectorValues quantizedValues = quantizedReader.GetQuantizedVectorValues("f");
                    IFlatVectorsScorer searchScorer = new Lucene104ScalarQuantizedVectorScorer(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
                    using (ICloseableRandomVectorScorerSupplier mergeScorers = quantizedReader.GetRandomVectorScorerSupplierForMerge(fieldInfo, writeState))
                    {
                        FloatVectorValues rawValues = r.GetFloatVectorValues("f");
                        IUpdateableRandomVectorScorer mergeScorer = mergeScorers.Scorer();
                        for (int i = 0; i < 5; i++)
                        {
                            int queryOrd = Random().NextInt(numDocs);
                            int targetOrd = Random().NextInt(numDocs);
                            // the search-time scorer normalizes a COSINE query before quantizing it
                            IRandomVectorScorer expected = searchScorer.GetRandomVectorScorer(VectorSimilarityFunction.Cosine, quantizedValues, rawValues.VectorValue(queryOrd));
                            mergeScorer.SetScoringOrdinal(queryOrd);
                            AssertEquals("encoding " + asymmetric.Name() + " query ord " + queryOrd + " target ord " + targetOrd, expected.Score(targetOrd), mergeScorer.Score(targetOrd), 1e-5F);
                        }
                    }
                }
            }
        }
    }

    public virtual void TestSingleVectorCase()
    {
        float[] vector = RandomVector(Random().NextInt(12, 500));
        foreach (VectorSimilarityFunction similarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            using (Directory dir = NewDirectory())
            using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig()))
            {
                Document doc = new Document();
                float[] docVector = similarityFunction == VectorSimilarityFunction.DotProduct ? VectorUtil.L2normalize(ArrayUtil.CopyArray(vector)) : vector;
                doc.Add(new KnnFloatVectorField("f", docVector, similarityFunction));
                w.AddDocument(doc);
                w.Commit();
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues("f");
                    KnnVectorValues.DocIndexIterator docIndexIterator = vectorValues.GetEnumerator();
                    if (Asserts.Enabled && !(vectorValues.Size() == 1))
                        throw new InvalidOperationException("(vectorValues.Count==1)");
                    while (docIndexIterator.NextDoc() != NoMoreDocs)
                    {
                        AssertArrayEquals(docVector, vectorValues.VectorValue(docIndexIterator.Index()), 0.00001F);
                    }

                    float[] randomVector = similarityFunction == VectorSimilarityFunction.DotProduct ? RandomNormalizedVector(vector.Length) : RandomVector(vector.Length);
                    float trueScore = similarityFunction.Compare(docVector, randomVector);
                    TopDocs td = r.SearchNearestVectors("f", randomVector, 1, AcceptDocs.FromLiveDocs(null, r.MaxDoc()), int.MaxValue);
                    AssertEquals(1, td.totalHits.value);
                    AssertTrue(td.scoreDocs[0].score >= 0);
                    // When it's the only vector in a segment, the score should be very close to the true
                    // score
                    AssertEquals(trueScore, td.scoreDocs[0].score, 0.01F);
                }
            }
        }
    }

    public virtual void TestLimits()
    {
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(-1, 20));
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(0, 20));
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(20, 0));
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(20, -1));
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(512 + 1, 20));
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(20, 3201));
        ExpectThrows(typeof(ArgumentException), () => new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.UnsignedByte, 20, 100, 1, new SameThreadExecutorService()));
    }

    // Ensures that all expected vector similarity functions are translatable in the format.
    public virtual void TestVectorSimilarityFuncs()
    {
        // This does not necessarily have to be all similarity functions, but
        // differences should be considered carefully.
        var expectedValues = Arrays.Stream(Enum.GetValues<VectorSimilarityFunction>()).ToList();
        AssertEquals(Lucene99HnswVectorsReader.SimilarityFunctions, expectedValues);
    }

    public virtual void TestSimpleOffHeapSize()
    {
        float[] vector = RandomVector(Random().NextInt(12, 500));
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig()))
        {
            Document doc = new Document();
            doc.Add(new KnnFloatVectorField("f", vector, VectorSimilarityFunction.DotProduct));
            w.AddDocument(doc);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    knnVectorsReader = knnVectorsReader.UnwrapReaderForField("f");
                    var fieldInfo = r.GetFieldInfos().FieldInfo("f");
                    var offHeap = knnVectorsReader.GetOffHeapByteSize(fieldInfo);
                    AssertEquals(vector.Length * sizeof(float), (long)offHeap["vec"]);
                    AssertNotNull(offHeap["vex"]);
                    long corrections = sizeof(float) + sizeof(float) + sizeof(float) + sizeof(int);
                    long expected = encoding.GetDocPackedLength(fieldInfo.GetVectorDimension()) + corrections;
                    AssertEquals(expected, (long)offHeap["veq"]);
                    AssertEquals(3, offHeap.Count);
                }
            }
        }
    }

    /// <summary>
    /// Verifies where merging gets the quantized scorer supplier used to build the HNSW graph: from
    /// query data the flat writer prepared ({@link
    /// Lucene104ScalarQuantizedVectorsWriter#mergeOneFlatVectorFieldForMergeScorer}) for asymmetric
    /// encodings, otherwise from {@link
    /// Lucene104ScalarQuantizedVectorsReader#getRandomVectorScorerSupplierForMerge}.
    /// </summary>
    public virtual void TestMergeScorer()
    {
        int dim = 8;

        foreach (ScalarEncoding scalarEncoding in Enum.GetValues<ScalarEncoding>())
        {
            foreach (VectorEncoding vectorEncoding in Enum.GetValues<VectorEncoding>())
            {
                if (vectorEncoding.IsFloatingPoint() == false)
                { // not applicable for BYTE
                    continue;
                }

                MergeScorerCounts counts = new MergeScorerCounts();
                IndexWriterConfig config = NewIndexWriterConfig(NoMergePolicy.Instance) /* no merges while indexing */ .SetCodec(TestUtil.AlwaysKnnVectorsFormat(new MergeScorerCountingFormat(scalarEncoding, counts))).SetMergeScheduler(new SerialMergeScheduler());

                using (Directory dir = NewDirectory())
                using (IndexWriter w = new IndexWriter(dir, config))
                {
                    for (int i = 0; i < 2; i++)
                    {
                        Document document = new Document();

                        IIndexableField field = vectorEncoding switch
                        {
                            VectorEncoding.Byte => throw new InvalidOperationException("not expected to run for byte vectors"),
                            VectorEncoding.Float16 => new KnnFloat16VectorField("v", RandomNormalizedFloat16Vector(dim), VectorSimilarityFunction.DotProduct),
                            VectorEncoding.Float32 => new KnnFloatVectorField("v", RandomNormalizedVector(dim), VectorSimilarityFunction.DotProduct)
                        };
                        document.Add(field);

                        w.AddDocument(document);
                        w.Commit();
                    }

                    string fields = vectorEncoding.Name() + " x " + scalarEncoding.Name();
                    string preparedMessage = fields + ": merge scorer data prepared by mergeOneFlatVectorFieldForMergeScorer";
                    string fromReaderMessage = fields + ": calls to getRandomVectorScorerSupplierForMerge";

                    // the merge scorer is only requested during merges, never on flush
                    AssertEquals(preparedMessage + " before merge", 0, counts.prepared.Get());
                    AssertEquals(fromReaderMessage + " before merge", 0, counts.fromReader.Get());

                    w.GetConfig().SetMergePolicy(new TieredMergePolicy());
                    w.ForceMerge(1);

                    // asymmetric encodings get their merge scorer from query data the flat writer prepared
                    // while merging; symmetric encodings ask the merged reader for it
                    bool expectPrepared = scalarEncoding.IsAsymmetric();
                    AssertEquals(preparedMessage, expectPrepared ? 1 : 0, counts.prepared.Get());
                    AssertEquals(fromReaderMessage, expectPrepared ? 0 : 1, counts.fromReader.Get());
                }
            }
        }
    }

    /// <summary>
    /// Counts how merges obtained the scorer supplier used to build the HNSW graph.
    /// </summary>
    private sealed class MergeScorerCounts
    {
        /// <summary>
        /// Non-null {@link MergeScorerData} returned by the flat writer while merging a field.
        /// </summary>
        internal readonly AtomicInt32 prepared = new AtomicInt32();

        /// <summary>
        /// Calls to {@link Lucene104ScalarQuantizedVectorsReader#getRandomVectorScorerSupplierForMerge}.
        /// </summary>
        internal readonly AtomicInt32 fromReader = new AtomicInt32();
    }

    /// <summary>
    /// Same as {@link Lucene104HnswScalarQuantizedVectorsFormat}, except that merges use a flat writer
    /// and reader that record in {@link MergeScorerCounts} where the merge scorer came from. Keeps the
    /// parent's name so that segments are still read back via SPI with the regular format.
    /// </summary>
    private sealed class MergeScorerCountingFormat : Lucene104HnswScalarQuantizedVectorsFormat
    {
        private readonly FlatVectorsFormat flatVectorsFormat;

        internal MergeScorerCountingFormat(ScalarEncoding encoding, MergeScorerCounts counts) : base(encoding, Lucene99HnswVectorsFormat.DefaultMaxConn, Lucene99HnswVectorsFormat.DefaultBeamWidth, 1, null, 0)
        {
            // tinySegmentsThreshold=0 so a graph (and hence the merge scorer) is always built
            FlatVectorsFormat @delegate = new Lucene104ScalarQuantizedVectorsFormat(encoding);
            FlatVectorsFormat rawVectorsFormat = new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
            Lucene104ScalarQuantizedVectorScorer scorer = new Lucene104ScalarQuantizedVectorScorer(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());

            this.flatVectorsFormat = new AnonymousFlatVectorsFormat(encoding, rawVectorsFormat, scorer, counts, @delegate);
        }

        private sealed class AnonymousFlatVectorsFormat(ScalarEncoding encoding, FlatVectorsFormat rawVectorsFormat, Lucene104ScalarQuantizedVectorScorer scorer, MergeScorerCounts counts, FlatVectorsFormat @delegate) : FlatVectorsFormat(@delegate.GetName())
        {
            public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
            {
                return new AnonymousLucene104ScalarQuantizedVectorsWriter(counts, state, encoding, rawVectorsFormat, scorer);
            }

            private sealed class AnonymousLucene104ScalarQuantizedVectorsWriter(MergeScorerCounts counts, SegmentWriteState state, ScalarEncoding encoding, FlatVectorsFormat rawVectorsFormat, Lucene104ScalarQuantizedVectorScorer scorer) : Lucene104ScalarQuantizedVectorsWriter(state, encoding, rawVectorsFormat.FieldsWriter(state), scorer)
            {
                public override IMergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
                {
                    IMergeScorerData prepared = base.MergeOneFlatVectorFieldForMergeScorer(fieldInfo, mergeState, needsMergeScorer);
                    if (prepared != null)
                    {
                        counts.prepared.IncrementAndGet();
                    }

                    return prepared;
                }
            }

            public override FlatVectorsReader FieldsReader(SegmentReadState state)
            {
                return new AnonymousLucene104ScalarQuantizedVectorsReader(counts, state, rawVectorsFormat, scorer);
            }

            private sealed class AnonymousLucene104ScalarQuantizedVectorsReader(MergeScorerCounts counts, SegmentReadState state, FlatVectorsFormat rawVectorsFormat, Lucene104ScalarQuantizedVectorScorer scorer) : Lucene104ScalarQuantizedVectorsReader(state, rawVectorsFormat.FieldsReader(state), scorer)
            {
                public override ICloseableRandomVectorScorerSupplier GetRandomVectorScorerSupplierForMerge(FieldInfo fieldInfo, SegmentWriteState segmentWriteState)
                {
                    counts.fromReader.IncrementAndGet();
                    return base.GetRandomVectorScorerSupplierForMerge(fieldInfo, segmentWriteState);
                }
            }

            public override int GetMaxDimensions(string fieldName)
            {
                return @delegate.GetMaxDimensions(fieldName);
            }
        }

        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            return new Lucene99HnswVectorsWriter(state, Lucene99HnswVectorsFormat.DefaultMaxConn, Lucene99HnswVectorsFormat.DefaultBeamWidth, flatVectorsFormat, flatVectorsFormat.FieldsWriter(state), 1, null, 0);
        }
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return false;
    }
}
