using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.Join;

public class TestParentBlockJoinFloat16KnnVectorQuery : ParentBlockJoinKnnVectorQueryTestCase
{
    internal override Query GetParentJoinKnnQuery(string fieldName, float[] queryVector, Query childFilter, int k, IBitSetProducer parentBitSet)
    {
        return new DiversifyingChildrenFloat16KnnVectorQuery(fieldName, FromFloat(queryVector), childFilter, k, parentBitSet);
    }

    internal override Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnFloat16VectorField(name, FromFloat(vector), VectorSimilarityFunction.Euclidean);
    }

    internal override Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        return new KnnFloat16VectorField(name, FromFloat(vector), vectorSimilarityFunction);
    }

    public virtual void TestVectorEncodingMismatch()
    {
        using (Directory d = NewDirectory())
        {
            using (IndexWriter w = new IndexWriter(d, new IndexWriterConfig() { MergePolicy = NewMergePolicy(Random(), false) }))
            {
                IList<Document> toAdd = new List<Document>();
                Document doc = new Document();
                doc.Add(GetKnnVectorField("field", new float[] { 1, 1 }, VectorSimilarityFunction.Cosine));
                toAdd.Add(doc);
                toAdd.Add(MakeParent(new int[] { 1 }));
                w.AddDocuments(toAdd);
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                IBitSetProducer parentFilter = ParentFilter(reader);
                Query kvq = new DiversifyingChildrenFloatKnnVectorQuery("field", new float[] { 1, 2 }, null, 2, parentFilter);
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Search(kvq, 3));

                Query byteKvq = new DiversifyingChildrenByteKnnVectorQuery("field", new byte[] { 1, 2 }, null, 2, parentFilter);
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Search(byteKvq, 3));
            }
        }
    }

    public virtual void TestScoreCosine()
    {
        using (Directory d = NewDirectory())
        {
            using (IndexWriter w = new IndexWriter(d, new IndexWriterConfig() { Codec = TestUtil.GetDefaultCodec(), MergePolicy = NewMergePolicy(Random(), false) }))
            {
                for (int j = 1; j <= 5; j++)
                {
                    IList<Document> toAdd = new List<Document>();
                    Document doc = new Document();
                    doc.Add(GetKnnVectorField("field", new float[] { j, j * j }, VectorSimilarityFunction.Cosine));
                    doc.Add(NewStringField("id", JavaText.Format(j), Field.Store.Yes));
                    toAdd.Add(doc);
                    toAdd.Add(MakeParent(new int[] { j }));
                    w.AddDocuments(toAdd);
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                AssertEquals(1, reader.Leaves.Count);
                IndexSearcher searcher = new IndexSearcher(reader);
                IBitSetProducer parentFilter = ParentFilter(searcher.IndexReader);
                DiversifyingChildrenFloat16KnnVectorQuery query = new DiversifyingChildrenFloat16KnnVectorQuery("field", FromFloat(new float[] { 2, 3 }), null, 3, parentFilter);
                /* score0 = ((2,3) * (1, 1) = 5) / (||2, 3|| * ||1, 1|| = sqrt(26)), then
                * normalized by (1 + x) /2.
                */
                float score0 = (float)((1 + (2 * 1 + 3 * 1) / Math.Sqrt((2 * 2 + 3 * 3) * (1 * 1 + 1 * 1))) / 2);

                /* score1 = ((2,3) * (2, 4) = 16) / (||2, 3|| * ||2, 4|| = sqrt(260)), then
                * normalized by (1 + x) /2
                */
                float score1 = (float)((1 + (2 * 2 + 3 * 4) / Math.Sqrt((2 * 2 + 3 * 3) * (2 * 2 + 4 * 4))) / 2);

                AssertScorerResults(searcher, query, new float[] { score0, score1 }, new string[] { "1", "2" }, 2);
            }
        }
    }

    public virtual void TestToString()
    {
        // test without filter
        Query query = GetParentJoinKnnQuery("field", new float[] { 0, 1 }, null, 10, null);
        AssertEquals("DiversifyingChildrenFloat16KnnVectorQuery:field[0,...][10]", query.ToString("ignored"));

        // test with filter
        Query filter = new TermQuery(new Term("id", "text"));
        query = GetParentJoinKnnQuery("field", new float[] { 0.0F, 1.0F }, filter, 10, null);
        AssertEquals("DiversifyingChildrenFloat16KnnVectorQuery:field[0,...][10][id:text]", query.ToString("ignored"));
    }

    internal override float[] RandomVector(int dim)
    {
        float[] v = new float[dim];
        Random random = Random();
        for (int i = 0; i < dim; i++)
        {
            v[i] = random.NextFloat();
        }

        return v;
    }

    private static short[] FromFloat(float[] queryVector)
    {
        short[] query = new short[queryVector.Length];
        for (int i = 0; i < queryVector.Length; i++)
        {
            query[i] = FloatUtils.FloatToFloat16(queryVector[i]);
        }

        return query;
    }
}
