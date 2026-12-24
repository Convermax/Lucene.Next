using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using ByteKnnVectorFieldSource = Lucene.Queries.Function.ValueSources.ByteKnnVectorFieldSource;
using ByteVectorSimilarityFunction = Lucene.Queries.Function.ValueSources.ByteVectorSimilarityFunction;
using ConstKnnByteVectorValueSource = Lucene.Queries.Function.ValueSources.ConstKnnByteVectorValueSource;
using ConstKnnFloatValueSource = Lucene.Queries.Function.ValueSources.ConstKnnFloatValueSource;
using FloatKnnVectorFieldSource = Lucene.Queries.Function.ValueSources.FloatKnnVectorFieldSource;
using FloatVectorSimilarityFunction = Lucene.Queries.Function.ValueSources.FloatVectorSimilarityFunction;

namespace Lucene.Queries.Function;

public class TestKnnVectorSimilarityFunctions : LuceneTestCase
{
    internal static Lucene.Store.Directory dir;
    internal static Analyzer analyzer;
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    internal static readonly IList<string> documents = new List<string> { "1", "2" };
    public TestKnnVectorSimilarityFunctions()
    {
        dir = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(analyzer);
        iwConfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig);
        Lucene.Documents.Document document = new Lucene.Documents.Document();
        document.Add(new StringField("id", "1", Field.Store.NO));
        document.Add(new SortedDocValuesField("id", new BytesRef("1")));
        document.Add(new KnnFloatVectorField("knnFloatField1", new float[] { 1.0F, 2.0F, 3.0F }));
        document.Add(new KnnFloatVectorField("knnFloatField2", new float[] { 5.2F, 3.2F, 3.1F }));
        // add only to the first document
        document.Add(new KnnFloatVectorField("knnFloatField3", new float[] { 1.0F, 1.0F, 1.0F }));
        document.Add(new KnnByteVectorField("knnByteField3", new byte[] { 1, 1, 1 }));
        document.Add(new KnnByteVectorField("knnByteField1", new byte[] { 1, 2, 3 }));
        document.Add(new KnnByteVectorField("knnByteField2", new byte[] { 4, 2, 3 }));
        iw.AddDocument(document);
        if (Usually(Random()))
        {
            iw.Commit();
        }

        Lucene.Documents.Document document2 = new Lucene.Documents.Document();
        document2.Add(new StringField("id", "2", Field.Store.NO));
        document2.Add(new SortedDocValuesField("id", new BytesRef("2")));
        document2.Add(new KnnFloatVectorField("knnFloatField1", new float[] { 1.0F, 2.0F, 3.0F }));
        document2.Add(new KnnFloatVectorField("knnFloatField2", new float[] { 5.2F, 3.2F, 3.1F }));
        document2.Add(new KnnByteVectorField("knnByteField1", new byte[] { 1, 2, 3 }));
        document2.Add(new KnnByteVectorField("knnByteField2", new byte[] { 4, 2, 3 }));
        iw.AddDocument(document2);
        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        iw.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        searcher = null;
        reader.Dispose();
        reader = null;
        dir.Dispose();
        dir = null;
        analyzer.Dispose();
        analyzer = null;
    }

    public virtual void VectorSimilarity_floatFieldVectors_shouldCompareMetrics()
    {
        var v1 = new FloatKnnVectorFieldSource("vector1");
        var v2 = new FloatKnnVectorFieldSource("vector2");
        var euclidean = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        var equivalent = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        var cosine = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.COSINE, v1, v2);
        QueryUtils.CheckEqual(new FunctionQuery(euclidean), new FunctionQuery(equivalent));
        QueryUtils.CheckUnequal(new FunctionQuery(euclidean), new FunctionQuery(cosine));
    }

    public virtual void VectorSimilarity_byteFieldVectors_shouldCompareMetrics()
    {
        var v1 = new ByteKnnVectorFieldSource("vector1");
        var v2 = new ByteKnnVectorFieldSource("vector2");
        var euclidean = new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        var equivalent = new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        var cosine = new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.COSINE, v1, v2);
        QueryUtils.CheckEqual(new FunctionQuery(euclidean), new FunctionQuery(equivalent));
        QueryUtils.CheckUnequal(new FunctionQuery(euclidean), new FunctionQuery(cosine));
    }

    public virtual void VectorSimilarity_float16FieldVectors_shouldCompareMetrics()
    {
        var v1 = new Float16KnnVectorFieldSource("vector1");
        var v2 = new Float16KnnVectorFieldSource("vector2");
        var euclidean = new Float16VectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        var equivalent = new Float16VectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        var cosine = new Float16VectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.COSINE, v1, v2);
        QueryUtils.CheckEqual(new FunctionQuery(euclidean), new FunctionQuery(equivalent));
        QueryUtils.CheckUnequal(new FunctionQuery(euclidean), new FunctionQuery(cosine));
    }

    [Fact]
    public virtual void VectorSimilarity_floatConstantVectors_shouldReturnFloatSimilarity()
    {
        var v1 = new ConstKnnFloatValueSource(new float[] { 1, 2, 3 });
        var v2 = new ConstKnnFloatValueSource(new float[] { 5, 4, 1 });
        AssertHits(new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.04F, 0.04F });
    }

    [Fact]
    public virtual void VectorSimilarity_byteConstantVectors_shouldReturnFloatSimilarity()
    {
        var v1 = new ConstKnnByteVectorValueSource(new byte[] { 1, 2, 3 });
        var v2 = new ConstKnnByteVectorValueSource(new byte[] { 2, 5, 6 });
        AssertHits(new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.05F, 0.05F });
    }

    [Fact]
    public virtual void VectorSimilarity_floatFieldVectors_shouldReturnFloatSimilarity()
    {
        var v1 = new FloatKnnVectorFieldSource("knnFloatField1");
        var v2 = new FloatKnnVectorFieldSource("knnFloatField2");
        AssertHits(new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.049776014F, 0.049776014F });
    }

    [Fact]
    public virtual void VectorSimilarity_byteFieldVectors_shouldReturnFloatSimilarity()
    {
        var v1 = new ByteKnnVectorFieldSource("knnByteField1");
        var v2 = new ByteKnnVectorFieldSource("knnByteField2");
        AssertHits(new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.1F, 0.1F });
    }

    [Fact]
    public virtual void VectorSimilarity_FloatConstAndFloatFieldVectors_shouldReturnFloatSimilarity()
    {
        var v1 = new ConstKnnFloatValueSource(new float[] { 1, 2, 4 });
        var v2 = new FloatKnnVectorFieldSource("knnFloatField1");
        AssertHits(new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.5F, 0.5F });
    }

    [Fact]
    public virtual void VectorSimilarity_ByteConstAndByteFieldVectors_shouldReturnFloatSimilarity()
    {
        var v1 = new ConstKnnByteVectorValueSource(new byte[] { 1, 2, 4 });
        var v2 = new ByteKnnVectorFieldSource("knnByteField1");
        AssertHits(new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.5F, 0.5F });
    }

    [Fact]
    public virtual void VectorSimilarity_missingFloatVectorField_shouldReturnZero()
    {
        var v1 = new ConstKnnFloatValueSource(new float[] { 2.0F, 1.0F, 1.0F });
        var v2 = new FloatKnnVectorFieldSource("knnFloatField3");
        AssertHits(new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.5F, 0.0F });
    }

    [Fact]
    public virtual void VectorSimilarity_missingByteVectorField_shouldReturnZero()
    {
        var v1 = new ConstKnnByteVectorValueSource(new byte[] { 2, 1, 1 });
        var v2 = new ByteKnnVectorFieldSource("knnByteField3");
        AssertHits(new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2), new float[] { 0.5F, 0.0F });
    }

    [Fact]
    public virtual void VectorSimilarity_twoVectorsWithDifferentDimensions_shouldRaiseException()
    {
        AssumeTrue("Test designed to work only with assertions enabled.", TEST_ASSERTS_ENABLED);
        ValueSource v1 = new ConstKnnByteVectorValueSource(new byte[] { 1, 2, 3, 4 });
        ValueSource v2 = new ByteKnnVectorFieldSource("knnByteField1");
        ByteVectorSimilarityFunction byteDenseVectorSimilarityFunction = new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(InvalidOperationException), (() => searcher.Search(new FunctionQuery(byteDenseVectorSimilarityFunction), 10)));
        v1 = new ConstKnnFloatValueSource(new float[] { 1.0F, 2.0F });
        v2 = new FloatKnnVectorFieldSource("knnFloatField1");
        FloatVectorSimilarityFunction floatDenseVectorSimilarityFunction = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(InvalidOperationException), (() => searcher.Search(new FunctionQuery(floatDenseVectorSimilarityFunction), 10)));
    }

    [Fact]
    public virtual void VectorSimilarity_byteAndFloatVectors_shouldRaiseException()
    {
        var v1 = new ConstKnnByteVectorValueSource(new byte[] { 1, 2, 3 });
        ValueSource v2 = new ByteKnnVectorFieldSource("knnByteField1");
        FloatVectorSimilarityFunction floatDenseVectorSimilarityFunction = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(NotSupportedException), (() => searcher.Search(new FunctionQuery(floatDenseVectorSimilarityFunction), 10)));
        v1 = new ConstKnnByteVectorValueSource(new byte[] { 1, 2, 3 });
        v2 = new FloatKnnVectorFieldSource("knnFloatField1");
        ByteVectorSimilarityFunction byteDenseVectorSimilarityFunction = new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(NotSupportedException), (() => searcher.Search(new FunctionQuery(byteDenseVectorSimilarityFunction), 10)));
    }

    [Fact]
    public virtual void VectorSimilarity_wrongFieldType_shouldRaiseException()
    {
        ValueSource v1 = new ByteKnnVectorFieldSource("knnByteField1");
        ValueSource v2 = new ByteKnnVectorFieldSource("knnFloatField2");
        ByteVectorSimilarityFunction byteDenseVectorSimilarityFunction = new ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(InvalidOperationException), (() => searcher.Search(new FunctionQuery(byteDenseVectorSimilarityFunction), 10)));
        v1 = new FloatKnnVectorFieldSource("knnByteField1");
        v2 = new FloatKnnVectorFieldSource("knnFloatField2");
        FloatVectorSimilarityFunction floatVectorSimilarityFunction = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(InvalidOperationException), (() => searcher.Search(new FunctionQuery(floatVectorSimilarityFunction), 10)));
        v1 = new FloatKnnVectorFieldSource("id");
        FloatVectorSimilarityFunction idVectorSimilarityFunction = new FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction.EUCLIDEAN, v1, v2);
        AssertThrows(typeof(InvalidOperationException), (() => searcher.Search(new FunctionQuery(idVectorSimilarityFunction), 10)));
    }

    private static void AssertHits(ValueSource func, float[] scores)
    {
        AssertHits(new FunctionQuery(func), scores);
        AssertHits(new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, func.AsDoubleValuesSource()), scores);
    }

    private static void AssertHits(Query q, float[] scores)
    {
        ScoreDoc[] expected = new ScoreDoc[scores.Length];
        int[] expectedDocs = new int[scores.Length];
        for (int i = 0; i < expected.Length; i++)
        {
            expectedDocs[i] = i;
            expected[i] = new ScoreDoc(i, scores[i]);
        }

        TopDocs docs = searcher.Search(q, documents.Count, new Sort(new SortField("id", SortField.Type.STRING)), true);
        CheckHits.CheckHitsQuery(q, expected, docs.scoreDocs, expectedDocs);
    }
}
