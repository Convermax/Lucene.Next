using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestVectorScorer : LuceneTestCase
{
    public virtual void TestFindAll()
    {
        VectorEncoding encoding = RandomPicks.RandomFrom(Random(), Enum.GetValues<VectorEncoding>());
        using (Directory indexStore = GetIndexStore("field", encoding, new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            if (Asserts.Enabled && !(reader.Leaves().Count == 1))
                throw new InvalidOperationException("reader.Leaves().Count==1");
            LeafReaderContext context = reader.Leaves()[0];
            IVectorScorer vectorScorer;
            switch (encoding)
            {
                case VectorEncoding.Byte:
                    vectorScorer = context.Reader().GetByteVectorValues("field").Scorer(new byte[] { 1, 2 });
                    break;
                case VectorEncoding.Float16:
                    Float16VectorValues val = context.Reader().GetFloat16VectorValues("field");
                    vectorScorer = val.Scorer(new short[] { FloatUtils.FloatToFloat16(1F), FloatUtils.FloatToFloat16(2F) });
                    break;
                case VectorEncoding.Float32:
                    vectorScorer = context.Reader().GetFloatVectorValues("field").Scorer(new float[] { 1, 2 });
                    break;
                default:
                    throw new ArgumentException("unexpected vector encoding: " + encoding.Name());
            }

            DocIdSetIterator iterator = vectorScorer.GetEnumerator();
            int numDocs = 0;
            while (iterator.NextDoc() != DocIdSetIterator.NoMoreDocs)
            {
                numDocs++;
            }

            AssertEquals(3, numDocs);
        }
    }

    public virtual void TestBulkDoesNotEagerlyAdvanceIterator()
    {
        FixedBitSet bits = new FixedBitSet(10);
        bits.Set(2);
        bits.Set(5);
        bits.Set(7);
        BitSetIterator sharedIterator = new BitSetIterator(bits, bits.Cardinality());
        IVectorScorer scorer = new AnonymousVectorScorer(sharedIterator);

        AssertEquals(-1, scorer.GetEnumerator().DocID());
        scorer.Bulk(null); // constructing a Bulk must not have any observable side effect
        AssertEquals(-1, scorer.GetEnumerator().DocID());

        FixedBitSet matchBits = new FixedBitSet(10);
        matchBits.Set(2);
        matchBits.Set(7);
        scorer.Bulk(new BitSetIterator(matchBits, matchBits.Cardinality()));
        AssertEquals(-1, scorer.GetEnumerator().DocID());
    }

    private sealed class AnonymousVectorScorer(BitSetIterator sharedIterator) : IVectorScorer
    {
        public float Score()
        {
            return 1F;
        }

        public DocIdSetIterator GetEnumerator()
        {
            return sharedIterator;
        }
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors as kNN vector fields
    /// </summary>
    private Directory GetIndexStore(string field, VectorEncoding encoding, params float[][] contents)
    {
        Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < contents.Length; ++i)
        {
            Document doc = new Document();
            if (encoding == VectorEncoding.Byte)
            {
                byte[] v = new byte[contents[i].Length];
                for (int j = 0; j < v.Length; j++)
                {
                    v[j] = (byte)(int)contents[i][j];
                }

                doc.Add(new KnnByteVectorField(field, v, VectorSimilarityFunction.Euclidean));
            }
            else if (encoding == VectorEncoding.Float16)
            {
                short[] v = new short[contents[i].Length];
                for (int j = 0; j < v.Length; j++)
                {
                    v[j] = FloatUtils.FloatToFloat16(contents[i][j]);
                }

                doc.Add(new KnnFloat16VectorField(field, v, VectorSimilarityFunction.Euclidean));
            }
            else
            {
                doc.Add(new KnnFloatVectorField(field, contents[i], VectorSimilarityFunction.Euclidean));
            }

            doc.Add(new StringField("id", "id" + i, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        // Add some documents without a vector
        for (int i = 0; i < 5; i++)
        {
            Document doc = new Document();
            doc.Add(new StringField("other", "value", Field.Store.No));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        return indexStore;
    }
}
