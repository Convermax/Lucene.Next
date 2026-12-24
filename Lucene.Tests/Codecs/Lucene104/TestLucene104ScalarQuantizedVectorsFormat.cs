using Lucene.Codecs.Lucene95;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Quantization;
using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsFormat;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
using static Lucene.Util.Quantization.QuantizedByteVectorValues.ScalarEncoding;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Codecs.Lucene104;

public class TestLucene104ScalarQuantizedVectorsFormat : BaseKnnVectorsFormatTestCase
{
    private ScalarEncoding encoding;
    private KnnVectorsFormat format;
    [Before]
    public override void SetUp()
    {
        var encodingValues = Enum.GetValues<ScalarEncoding>();
        encoding = encodingValues[Random().NextInt(encodingValues.Length)];
        format = new Lucene104ScalarQuantizedVectorsFormat(encoding);
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return TestUtil.AlwaysKnnVectorsFormat(format);
    }

    public virtual void TestSearch()
    {
        string fieldName = "field";
        int numVectors = Random().NextInt(99, 500);
        int dims = Random().NextInt(4, 65);
        float[] vector = RandomVector(dims);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        KnnFloatVectorField knnField = new KnnFloatVectorField(fieldName, vector, similarityFunction);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    knnField.SetVectorValue(RandomVector(dims));
                    doc.Add(knnField);
                    w.AddDocument(doc);
                }

                w.Commit();
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    IndexSearcher searcher = new IndexSearcher(reader);
                    int k = Random().NextInt(5, 50);
                    float[] queryVector = RandomVector(dims);
                    Query q = new KnnFloatVectorQuery(fieldName, queryVector, k);
                    TopDocs collectedDocs = searcher.Search(q, k);
                    AssertEquals(k, collectedDocs.totalHits.value);
                    AssertEquals(TotalHits.Relation.EQUAL_TO, collectedDocs.totalHits.relation);
                }
            }
        }
    }

    public virtual void TestFloat16Search()
    {
        string fieldName = "field";
        int numVectors = Random().NextInt(99, 500);
        int dims = 2 * Random().NextInt(2, 33);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        KnnFloat16VectorField knnField = new KnnFloat16VectorField(fieldName, RandomNormalizedFloat16Vector(dims), similarityFunction);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    knnField.SetVectorValue(RandomNormalizedFloat16Vector(dims));
                    doc.Add(knnField);
                    w.AddDocument(doc);
                }

                w.Commit();

                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    IndexSearcher searcher = new IndexSearcher(reader);
                    int k = Random().NextInt(5, 50);
                    short[] queryVector = RandomNormalizedFloat16Vector(dims);
                    // Routes scoring through Lucene104ScalarQuantizedVectorScorer's short[] (fp16) branch.
                    Query q = new KnnFloat16VectorQuery(fieldName, queryVector, k);
                    TopDocs collectedDocs = searcher.Search(q, k);
                    AssertEquals(k, collectedDocs.totalHits.value);
                    AssertEquals(TotalHits.Relation.EQUAL_TO, collectedDocs.totalHits.relation);
                }
            }
        }
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene104ScalarQuantizedVectorsFormat(" + "name=Lucene104ScalarQuantizedVectorsFormat, " + "encoding=UNSIGNED_BYTE, " + "flatVectorScorer=Lucene104ScalarQuantizedVectorScorer(nonQuantizedDelegate={0}()), " + "rawVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer={1}()))";
        var defaultScorer = String.Format(Locale.ROOT, expectedPattern, "DefaultFlatVectorScorer", "DefaultFlatVectorScorer");
        var memSegScorer = String.Format(Locale.ROOT, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer", "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public AnonymousFilterCodec(string name, Codec @delegate) : base(name, @delegate)
        {
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene104ScalarQuantizedVectorsFormat();
        }
    }

    public override void TestRandomWithUpdatesAndGraph()
    {
    }

    public override void TestSearchWithVisitedLimit()
    {
    }

    /// <summary>
    /// Regression test: when source segments have deleted documents, the per-field centroid recomputed
    /// during a merge must be the mean of the live full-precision vectors only. Deleted documents must
    /// not contribute to the centroid.
    /// </summary>
    public virtual void TestCentroidSkipsDeletedDocsOnMerge()
    {
        string fieldName = "field";
        int dims = 8;
        // Use a non-normalizing similarity so the stored centroid is the plain mean of live vectors.
        VectorSimilarityFunction similarityFunction = VectorSimilarityFunction.EUCLIDEAN;

        // Two groups of vectors: "keep" vectors all equal to 1.0, "delete" vectors all equal to 100.0.
        // After deleting every "delete" doc, the merged centroid must equal the all-ones vector.
        // If deleted docs were (incorrectly) included, each component would be pulled toward 100.0.
        int numKeep = 20;
        int numDelete = 15;

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                // "keep" docs get ids with a "keep-" prefix (value 1.0); "delete" docs get ids with a
                // "del-" prefix (value 100.0). We later delete every "del-" doc by term.
                int keepId = 0;
                int delId = 0;
                // Segment 1: half the keep docs and half the delete docs.
                for (int i = 0; i < numKeep / 2; i++)
                {
                    w.AddDocument(CentroidDoc(fieldName, "keep-" + keepId++, ConstantVector(dims, 1.0F), similarityFunction));
                }

                for (int i = 0; i < numDelete / 2; i++)
                {
                    w.AddDocument(CentroidDoc(fieldName, "del-" + delId++, ConstantVector(dims, 100.0F), similarityFunction));
                }

                w.Commit();

                // Segment 2: the remaining keep and delete docs.
                for (int i = numKeep / 2; i < numKeep; i++)
                {
                    w.AddDocument(CentroidDoc(fieldName, "keep-" + keepId++, ConstantVector(dims, 1.0F), similarityFunction));
                }

                for (int i = numDelete / 2; i < numDelete; i++)
                {
                    w.AddDocument(CentroidDoc(fieldName, "del-" + delId++, ConstantVector(dims, 100.0F), similarityFunction));
                }

                w.Commit();

                // Delete every "del-" doc (all the 100.0-valued vectors).
                for (int d = 0; d < numDelete; d++)
                {
                    w.DeleteDocuments(new Term("id", "del-" + d));
                }

                w.Commit();

                // Force merge into a single segment: the centroid is recalculated over source segment(s)
                // that carry deletions, which must be skipped.
                w.ForceMerge(1);

                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    AssertEquals(numKeep, vectorValues.Size());

                    QuantizedByteVectorValues qvectorValues = ((Lucene104ScalarQuantizedVectorsReader.ScalarQuantizedVectorValues)vectorValues).GetQuantizedVectorValues();
                    float[] centroid = qvectorValues.GetCentroid();
                    AssertEquals(dims, centroid.Length);

                    // The correct centroid is exactly the all-ones vector.
                    for (int j = 0; j < dims; j++)
                    {
                        AssertEquals("centroid component " + j + " must ignore deleted docs", 1.0F, centroid[j], 1e-4F);
                    }
                }
            }
        }
    }

    private static Lucene.Documents.Document CentroidDoc(string fieldName, string id, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new StringField("id", id, Field.Store.NO));
        doc.Add(new KnnFloatVectorField(fieldName, vector, similarityFunction));
        return doc;
    }

    private static float[] ConstantVector(int dims, float value)
    {
        float[] v = new float[dims];
        Arrays.Fill(v, value);
        return v;
    }

    public virtual void TestQuantizedVectorsWriteAndRead()
    {
        string fieldName = "field";
        int numVectors = Random().NextInt(99, 500);
        int dims = Random().NextInt(4, 65);
        float[] vector = RandomVector(dims);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        KnnFloatVectorField knnField = new KnnFloatVectorField(fieldName, vector, similarityFunction);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    knnField.SetVectorValue(RandomVector(dims));
                    doc.Add(knnField);
                    w.AddDocument(doc);
                    if (i % 101 == 0)
                    {
                        w.Commit();
                    }
                }

                w.Commit();
                w.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    FloatVectorValues vectorValues = r.GetFloatVectorValues(fieldName);
                    AssertEquals(vectorValues.Size(), numVectors);
                    QuantizedByteVectorValues qvectorValues = ((Lucene104ScalarQuantizedVectorsReader.ScalarQuantizedVectorValues)(vectorValues)).GetQuantizedVectorValues();
                    float[] centroid = qvectorValues.GetCentroid();
                    AssertEquals(centroid.Length, dims);
                    OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(similarityFunction);
                    byte[] scratch = new byte[encoding.GetDiscreteDimensions(dims)];
                    byte[] expectedVector = new byte[encoding.GetDocPackedLength(scratch.Length)];
                    if (similarityFunction == VectorSimilarityFunction.COSINE)
                    {
                        vectorValues = new NormalizedFloatVectorValues(vectorValues);
                    }

                    KnnVectorValues.DocIndexIterator docIndexIterator = vectorValues.GetEnumerator();
                    while (docIndexIterator.NextDoc() != NO_MORE_DOCS)
                    {
                        OptimizedScalarQuantizer.QuantizationResult corrections = quantizer.ScalarQuantize(vectorValues.VectorValue(docIndexIterator.Index()), scratch, encoding.GetBits(), centroid);
                        switch (encoding)
                        {
                            case ScalarEncoding.UNSIGNED_BYTE:
                            case ScalarEncoding.SEVEN_BIT:
                                Array.Copy(scratch, 0, expectedVector, 0, dims);
                                break;
                            case ScalarEncoding.PACKED_NIBBLE:
                                OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, expectedVector);
                                break;
                            case ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE:
                                OptimizedScalarQuantizer.PackAsBinary(scratch, expectedVector);
                                break;
                            case ScalarEncoding.DIBIT_QUERY_NIBBLE:
                                OptimizedScalarQuantizer.TransposeDibit(scratch, expectedVector);
                                break;
                        }

                        AssertArrayEquals(expectedVector, qvectorValues.VectorValue(docIndexIterator.Index()));
                        var actualCorrections = qvectorValues.GetCorrectiveTerms(docIndexIterator.Index());
                        AssertEquals(corrections.lowerInterval, actualCorrections.lowerInterval, 0.00001F);
                        AssertEquals(corrections.upperInterval, actualCorrections.upperInterval, 0.00001F);
                        AssertEquals(corrections.additionalCorrection, actualCorrections.additionalCorrection, 0.00001F);
                        AssertEquals(corrections.quantizedComponentSum, actualCorrections.quantizedComponentSum);
                    }
                }
            }
        }
    }

    public virtual void TestCorrectiveTermsAfterReadingAnotherOrdinal()
    {
        int dims = Random().NextInt(4, 65);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < 2; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloatVectorField("field", RandomVector(dims), VectorSimilarityFunction.EUCLIDEAN));
                    w.AddDocument(doc);
                }

                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    QuantizedByteVectorValues values = ((Lucene104ScalarQuantizedVectorsReader.ScalarQuantizedVectorValues)GetOnlyLeafReader(reader).GetFloatVectorValues("field")).GetQuantizedVectorValues();
                    OptimizedScalarQuantizer.QuantizationResult expected = values.GetCorrectiveTerms(0);
                    // cache vector 0, then read only the corrective terms of vector 1
                    values.VectorValue(0);
                    values.GetCorrectiveTerms(1);
                    AssertEquals(expected, values.GetCorrectiveTerms(0));
                }
            }
        }
    }

    /// <summary>
    /// fp16 counterpart of {@link #testQuantizedVectorsWriteAndRead()}: indexes float16 vectors and
    /// verifies the persisted quantized bytes and corrective terms match a reference re-quantization.
    /// The reference mirrors the writer's fp16 path exactly, inflating fp16 to fp32 and normalizing
    /// for COSINE before quantizing, so the comparison is byte-exact rather than MAE-based.
    /// </summary>
    public virtual void TestFloat16QuantizedVectorsWriteAndRead()
    {
        string fieldName = "field";
        int numVectors = Random().NextInt(99, 500);
        int dims = 2 * Random().NextInt(2, 33);

        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        KnnFloat16VectorField knnField = new KnnFloat16VectorField(fieldName, RandomNormalizedFloat16Vector(dims), similarityFunction);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    knnField.SetVectorValue(RandomNormalizedFloat16Vector(dims));
                    doc.Add(knnField);
                    w.AddDocument(doc);
                    if (i % 101 == 0)
                    {
                        w.Commit();
                    }
                }

                w.Commit();
                w.ForceMerge(1);

                using (IndexReader reader = DirectoryReader.Open(w))
                {
                    LeafReader r = GetOnlyLeafReader(reader);
                    Float16VectorValues vectorValues = r.GetFloat16VectorValues(fieldName);
                    AssertEquals(vectorValues.Size(), numVectors);
                    QuantizedByteVectorValues qvectorValues = ((Lucene104ScalarQuantizedVectorsReader.ScalarQuantizedFloat16VectorValues)vectorValues).GetQuantizedVectorValues();
                    float[] centroid = qvectorValues.GetCentroid();
                    AssertEquals(centroid.Length, dims);

                    OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(similarityFunction);
                    byte[] scratch = new byte[encoding.GetDiscreteDimensions(dims)];
                    byte[] expectedVector = new byte[encoding.GetDocPackedLength(scratch.Length)];
                    float[] inflated = new float[dims];

                    KnnVectorValues.DocIndexIterator docIndexIterator = vectorValues.GetEnumerator();
                    while (docIndexIterator.NextDoc() != NO_MORE_DOCS)
                    {
                        // Reproduce the writer's fp16 reference: inflate to fp32, normalize for COSINE.
                        short[] raw = vectorValues.VectorValue(docIndexIterator.Index());
                        for (int i = 0; i < dims; i++)
                        {
                            inflated[i] = FloatUtils.Float16ToFloat(raw[i]);
                        }

                        if (similarityFunction == VectorSimilarityFunction.COSINE)
                        {
                            VectorUtil.L2normalize(inflated);
                        }

                        OptimizedScalarQuantizer.QuantizationResult corrections = quantizer.ScalarQuantize(inflated, scratch, encoding.GetBits(), centroid);
                        switch (encoding)
                        {
                            case UNSIGNED_BYTE:
                            case SEVEN_BIT:
                                Array.Copy(scratch, 0, expectedVector, 0, dims);
                                break;
                            case PACKED_NIBBLE:
                                OffHeapScalarQuantizedVectorValues.PackNibbles(scratch, expectedVector);
                                break;
                            case SINGLE_BIT_QUERY_NIBBLE:
                                OptimizedScalarQuantizer.PackAsBinary(scratch, expectedVector);
                                break;
                            case DIBIT_QUERY_NIBBLE:
                                OptimizedScalarQuantizer.TransposeDibit(scratch, expectedVector);
                                break;
                        }

                        AssertArrayEquals(expectedVector, qvectorValues.VectorValue(docIndexIterator.Index()));
                        var actualCorrections = qvectorValues.GetCorrectiveTerms(docIndexIterator.Index());
                        AssertEquals(corrections.lowerInterval, actualCorrections.lowerInterval, 0.00001F);
                        AssertEquals(corrections.upperInterval, actualCorrections.upperInterval, 0.00001F);
                        AssertEquals(corrections.additionalCorrection, actualCorrections.additionalCorrection, 0.00001F);
                        AssertEquals(corrections.quantizedComponentSum, actualCorrections.quantizedComponentSum);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Reads float16 vectors back from an index whose raw {@code .vec} data has been dropped, so
    /// values are reconstructed through {@link OffHeapScalarQuantizedFloat16VectorValues}, and asserts
    /// they stay within the quantization error bound.
    /// </summary>
    public virtual void TestReadQuantizedFloat16VectorWithEmptyRawVectors()
    {
        string vectorFieldName = "vec1";
        int numVectors = 1 + Random().NextInt(50);
        int dim = 2 * Random().NextInt(1, 33);
        // Quantization error bound, plus a small slack for the extra fp16 rounding applied on top of
        // quantization (both the stored input and the dequantized output are fp16-rounded).
        float eps = (1F / (float)(1 << GetQuantizationBits())) + 1e-3F;
        VectorSimilarityFunction similarityFunction = RandomSimilarity();

        // Build fp16 (short-bit) source vectors; keep them to form the MAE reference on read-back.
        IList<short[]> vectors = new List<short[]>(numVectors);
        for (int i = 0; i < numVectors; i++)
        {
            vectors.Add(RandomNormalizedFloat16Vector(dim));
        }

        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            dir.SetCheckIndexOnClose(false); // raw .vec is deliberately emptied below

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMaxBufferedDocs(numVectors + 1).SetRAMBufferSizeMB(Lucene.Index.IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NoMergePolicy.INSTANCE).SetUseCompoundFile(false).SetCodec(GetCodecForFloatVectorFallbackTest())))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloat16VectorField(vectorFieldName, vectors[i], similarityFunction));
                    w.AddDocument(doc);
                }
            }

            // Drop the raw float16 vectors, leaving only the quantized data.
            SimulateEmptyRawVectors(dir);

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    knnVectorsReader = knnVectorsReader.UnwrapReaderForField(vectorFieldName);
                    // With raw vectors dropped this routes through OffHeapScalarQuantizedFloat16VectorValues.
                    Float16VectorValues float16VectorValues = knnVectorsReader.GetFloat16VectorValues(vectorFieldName);
                    if (float16VectorValues.Size() > 0)
                    {
                        KnnVectorValues.DocIndexIterator iter = float16VectorValues.GetEnumerator();
                        for (int docId = iter.NextDoc(); docId != NO_MORE_DOCS; docId = iter.NextDoc())
                        {
                            short[] dequantizedVector = float16VectorValues.VectorValue(iter.Index());
                            short[] originalVector = vectors[docId];
                            float mae = 0;
                            for (int i = 0; i < dim; i++)
                            {
                                mae += Math.Abs(FloatUtils.Float16ToFloat(dequantizedVector[i]) - FloatUtils.Float16ToFloat(originalVector[i]));
                            }

                            mae /= dim;
                            AssertTrue("bits: " + GetQuantizationBits() + " mae: " + JavaText.Format(mae) + " > eps: " + JavaText.Format(eps), mae <= eps);
                        }
                    }
                    else
                    {
                        Fail("float16VectorValues size should be non zero");
                    }
                }
                else
                {
                    Fail("reader is not CodecReader");
                }
            }
        }
    }

    /// <summary>
    /// Tests that dropping the raw float16 vectors does not change scoring. {@link
    /// Float16VectorValues#scorer(short[])} is documented to score against the quantized vectors when
    /// the underlying format quantizes, so a quantized index must produce identical scores before and
    /// after its raw vector file is emptied.
    /// </summary>
    public virtual void TestFloat16ScoresUnchangedWithEmptyRawVectors()
    {
        string vectorFieldName = "vec1";
        int numVectors = 1 + Random().NextInt(50);
        int dim = 2 * Random().NextInt(1, 33);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        short[] query = RandomNormalizedFloat16Vector(dim);

        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            dir.SetCheckIndexOnClose(false); // raw .vec is deliberately emptied below

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMaxBufferedDocs(numVectors + 1).SetRAMBufferSizeMB(Lucene.Index.IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NoMergePolicy.INSTANCE).SetUseCompoundFile(false).SetCodec(GetCodecForFloatVectorFallbackTest())))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new KnnFloat16VectorField(vectorFieldName, RandomNormalizedFloat16Vector(dim), similarityFunction));
                    w.AddDocument(doc);
                }
            }

            // Scores while the raw float16 vectors are still present.
            Dictionary<int, float> expectedScores = ScoreAllFloat16Docs(dir, vectorFieldName, query);
            AssertEquals("expected every document to be scored", numVectors, expectedScores.Count);

            SimulateEmptyRawVectors(dir);

            // Both reads are expected to score against the same quantized vectors, so the scores must
            // match exactly rather than merely within a quantization-error tolerance.
            Dictionary<int, float> actualScores = ScoreAllFloat16Docs(dir, vectorFieldName, query);
            AssertEquals(expectedScores.KeySet(), actualScores.KeySet());
            foreach (KeyValuePair<int, float> entry in expectedScores.EntrySet())
            {
                AssertEquals("score changed for doc " + entry.Key + " after dropping raw vectors", entry.Value, actualScores[entry.Key], 0F);
            }
        }
    }

    /// <summary>
    /// Scores every document holding a float16 vector for {@code field} against {@code query}, keyed
    /// by doc id. Keying by doc id rather than ordinal keeps the comparison meaningful even when a
    /// different {@link Float16VectorValues} implementation backs the iterator.
    /// </summary>
    private Dictionary<int, float> ScoreAllFloat16Docs(Lucene.Store.Directory dir, string field, short[] query)
    {
        Dictionary<int, float> scores = new Dictionary<int, float>();
        using (IndexReader reader = DirectoryReader.Open(dir))
        {
            LeafReader leafReader = GetOnlyLeafReader(reader);
            if (leafReader is CodecReader codecReader)
            {
                KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader().UnwrapReaderForField(field);
                Float16VectorValues float16VectorValues = knnVectorsReader.GetFloat16VectorValues(field);
                AssertNotNull(float16VectorValues);
                VectorScorer scorer = float16VectorValues.Scorer(query);
                AssertNotNull(scorer);
                DocIdSetIterator iterator = scorer.GetEnumerator();
                for (int doc = iterator.NextDoc(); doc != NO_MORE_DOCS; doc = iterator.NextDoc())
                {
                    scores.Put(doc, scorer.Score());
                }
            }
            else
            {
                Fail("reader is not CodecReader");
            }
        }

        return scores;
    }

    protected override bool SupportsFloatVectorFallback()
    {
        return true;
    }

    protected override int GetQuantizationBits()
    {
        return encoding.GetBits();
    }

    /// <summary>
    /// Simulates empty raw vectors by modifying index files.
    /// </summary>
    protected override void SimulateEmptyRawVectors(Lucene.Store.Directory dir)
    {
        string[] indexFiles = dir.ListAll();
        string RAW_VECTOR_EXTENSION = "vec";
        string VECTOR_META_EXTENSION = "vemf";
        foreach (string file in indexFiles)
        {
            if (file.EndsWith("." + RAW_VECTOR_EXTENSION))
            {
                ReplaceWithEmptyVectorFile(dir, file);
            }
            else if (file.EndsWith("." + VECTOR_META_EXTENSION))
            {
                UpdateVectorMetadataFile(dir, file);
            }
        }
    }

    /// <summary>
    /// Replaces a raw vector file with an empty one that has valid header/footer.
    /// </summary>
    private void ReplaceWithEmptyVectorFile(Lucene.Store.Directory dir, string fileName)
    {
        byte[] indexHeader;
        using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
        {
            indexHeader = CodecUtil.ReadIndexHeader(@in);
        }

        dir.DeleteFile(fileName);
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
        {
            // Write header
            @out.WriteBytes(indexHeader, 0, indexHeader.Length);
            // Write footer (no content in between)
            CodecUtil.WriteFooter(@out);
        }
    }

    /// <summary>
    /// Updates vector metadata file to indicate zero vector length.
    /// </summary>
    private void UpdateVectorMetadataFile(Lucene.Store.Directory dir, string fileName)
    {
        // Read original metadata
        byte[] indexHeader;
        int fieldNumber, vectorEncoding, vectorSimilarityFunction, dimension;
        long vectorStartPos;
        using (IndexInput @in = dir.OpenInput(fileName, IOContext.DEFAULT))
        {
            indexHeader = CodecUtil.ReadIndexHeader(@in);
            fieldNumber = @in.ReadInt();
            vectorEncoding = @in.ReadInt();
            vectorSimilarityFunction = @in.ReadInt();
            vectorStartPos = @in.ReadVLong();
            // Skip original vector length
            @in.ReadVLong();
            dimension = @in.ReadVInt();
        }

        // Create updated metadata file
        dir.DeleteFile(fileName);
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, IOContext.DEFAULT))
        {
            // Write header
            @out.WriteBytes(indexHeader, 0, indexHeader.Length);
            // Write metadata with zero vector length
            @out.WriteInt(fieldNumber);
            @out.WriteInt(vectorEncoding);
            @out.WriteInt(vectorSimilarityFunction);
            @out.WriteVLong(vectorStartPos);
            // Set vector length to 0
            @out.WriteVLong(0);
            @out.WriteVInt(dimension);
            @out.WriteInt(0);
            // Write configuration
            OrdToDocDISIReaderConfiguration.WriteStoredMeta(DIRECT_MONOTONIC_BLOCK_SHIFT, @out, null, 0, 0, null);
            // Mark end of fields and write footer
            @out.WriteInt(-1);
            CodecUtil.WriteFooter(@out);
        }
    }
}
