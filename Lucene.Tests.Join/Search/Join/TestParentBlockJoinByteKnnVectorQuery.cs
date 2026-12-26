using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestParentBlockJoinByteKnnVectorQuery : ParentBlockJoinKnnVectorQueryTestCase
{
    internal override Query GetParentJoinKnnQuery(string fieldName, float[] queryVector, Query childFilter, int k, IBitSetProducer parentBitSet)
    {
        return new DiversifyingChildrenByteKnnVectorQuery(fieldName, FromFloat(queryVector), childFilter, k, parentBitSet);
    }

    internal override Field GetKnnVectorField(string name, float[] vector)
    {
        return new KnnByteVectorField(name, FromFloat(vector));
    }

    internal override Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        return new KnnByteVectorField(name, FromFloat(vector), vectorSimilarityFunction);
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

                Query float16Kvq = new DiversifyingChildrenFloat16KnnVectorQuery("field", new short[] { FloatUtils.FloatToFloat16(1), FloatUtils.FloatToFloat16(2) }, null, 2, parentFilter);
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Search(float16Kvq, 3));
            }
        }
    }

    public virtual void TestToString()
    {
        // test without filter
        Query query = GetParentJoinKnnQuery("field", new float[] { 0, 1 }, null, 10, null);
        AssertEquals("DiversifyingChildrenByteKnnVectorQuery:field[0,...][10]", query.ToString("ignored"));

        // test with filter
        Query filter = new TermQuery(new Term("id", "text"));
        query = GetParentJoinKnnQuery("field", new float[] { 0, 1 }, filter, 10, null);
        AssertEquals("DiversifyingChildrenByteKnnVectorQuery:field[0,...][10][id:text]", query.ToString("ignored"));
    }

    private static byte[] FromFloat(float[] queryVector)
    {
        byte[] query = new byte[queryVector.Length];
        for (int i = 0; i < queryVector.Length; i++)
        {
            if (Asserts.Enabled && !(queryVector[i] == (sbyte)queryVector[i]))
                throw new InvalidOperationException("queryVector[i]==(sbyte)queryVector[i]");
            query[i] = unchecked((byte)(sbyte)queryVector[i]);
        }

        return query;
    }

    internal override float[] RandomVector(int dim)
    {
        BytesRef v = TestUtil.RandomBinaryTerm(Random(), dim);
        // clip at -127 to avoid overflow
        for (int i = v.Offset; i < v.Offset + v.Length; i++)
        {
            if ((sbyte)v.Bytes[i] == -128)
            {
                v.Bytes[i] = unchecked((byte)(sbyte)-127);
            }
        }

        if (Asserts.Enabled && !(v.Offset == 0))
            throw new InvalidOperationException("v.Offset==0");
        byte[] b = v.Bytes;
        float[] v1 = new float[b.Length];
        int vi = 0;
        for (int i = 0; i < v.Length; i++)
        {
            v1[vi++] = (sbyte)b[i];
        }

        return v1;
    }
}
