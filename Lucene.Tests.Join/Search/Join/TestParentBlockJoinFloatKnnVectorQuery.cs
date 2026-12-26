using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.Join;

public class TestParentBlockJoinFloatKnnVectorQuery : ParentBlockJoinKnnVectorQueryTestCase
{
    internal override Query GetParentJoinKnnQuery(string fieldName, float[] queryVector, Query childFilter, int k, IBitSetProducer parentBitSet)
    {
        return new DiversifyingChildrenFloatKnnVectorQuery(fieldName, queryVector, childFilter, k, parentBitSet);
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
                Query kvq = new DiversifyingChildrenByteKnnVectorQuery("field", new byte[] { 1, 2 }, null, 2, parentFilter);
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Search(kvq, 3));

                Query float16Kvq = new DiversifyingChildrenFloat16KnnVectorQuery("field", new short[] { FloatUtils.FloatToFloat16(1), FloatUtils.FloatToFloat16(2) }, null, 2, parentFilter);
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Search(float16Kvq, 3));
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
                DiversifyingChildrenFloatKnnVectorQuery query = new DiversifyingChildrenFloatKnnVectorQuery("field", new float[] { 2, 3 }, null, 3, parentFilter);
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
        AssertEquals("DiversifyingChildrenFloatKnnVectorQuery:field[0.0,...][10]", query.ToString("ignored"));

        // test with filter
        Query filter = new TermQuery(new Term("id", "text"));
        query = GetParentJoinKnnQuery("field", new float[] { 0.0F, 1.0F }, filter, 10, null);
        AssertEquals("DiversifyingChildrenFloatKnnVectorQuery:field[0.0,...][10][id:text]", query.ToString("ignored"));
    }

    internal override Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnFloatVectorField(name, vector);
    }

    internal override Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        return new KnnFloatVectorField(name, vector, vectorSimilarityFunction);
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
}
