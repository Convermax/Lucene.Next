using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestLateInteractionFloatValuesSource : LuceneTestCase
{
    private static readonly int Dimension = 16;
    private static readonly string LateIField = "lateIF";
    public virtual void TestValidations()
    {
        ExpectThrows(typeof(ArgumentException), () => new LateInteractionFloatValuesSource("fieldName", null, default));
        ExpectThrows(typeof(ArgumentException), () => new LateInteractionFloatValuesSource("fieldName", new float[0][], default));
        float[][] emptyTokens = new float[1][];
        emptyTokens[0] = new float[0];
        ExpectThrows(typeof(ArgumentException), () => new LateInteractionFloatValuesSource("fieldName", emptyTokens, default));
        float[][] valueBad = new float[Random().NextInt(3, 12)][];
        for (int i = 0; i < valueBad.Length; i++)
        {
            if (Random().NextBoolean())
            {
                valueBad[i] = TestVectorUtil.RandomVector(Dimension);
            }
            else
            {
                valueBad[i] = TestVectorUtil.RandomVector(Dimension + 1);
            }
        }
    }

    public virtual void TestValues()
    {
        List<float[][]> corpus = new List<float[][]>();
        int numDocs = AtLeast(100);
        int numSegments = Random().NextInt(2, 5);
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        LateInteractionFloatValuesSource.ScoreFunction scoreFunction = Enum.GetValues<LateInteractionFloatValuesSource.ScoreFunction>()[Random().NextInt(Enum.GetValues<LateInteractionFloatValuesSource.ScoreFunction>().Length)];
        using (Directory dir = NewDirectory())
        {
            int id = 0;
            using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        Document doc = new Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip value for some docs to create sparse field
                            doc.Add(new IntField("has_li_vector", 0, Field.Store.Yes));
                        }
                        else
                        {
                            float[][] value = CreateMultiVector();
                            corpus.Add(value);
                            doc.Add(new IntField("id", id++, Field.Store.Yes));
                            doc.Add(new LateInteractionField(LateIField, value));
                            doc.Add(new IntField("has_li_vector", 1, Field.Store.Yes));
                        }

                        w.AddDocument(doc);
                        w.Flush();
                    }
                }

                // add a segment with no vectors
                for (int i = 0; i < 10; i++)
                {
                    Document doc = new Document();
                    doc.Add(new IntField("has_li_vector", 0, Field.Store.Yes));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            float[][] queryVector = CreateMultiVector();
            LateInteractionFloatValuesSource source = new LateInteractionFloatValuesSource(LateIField, queryVector, vectorSimilarityFunction, (a, b, s) => scoreFunction.Compare(a, b, s));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    DoubleValues values = source.GetValues(ctx, null);
                    FieldInfo fi = ctx.Reader().GetFieldInfos().FieldInfo(LateIField);
                    if (fi == null)
                    {
                        AssertEquals(values, DoubleValues.Empty);
                        continue;
                    }

                    BinaryDocValues disi = ctx.Reader().GetBinaryDocValues(LateIField);
                    StoredFields storedFields = ctx.Reader().StoredFields();
                    while (disi.NextDoc() != DocIdSetIterator.NoMoreDocs)
                    {
                        int doc = disi.DocID();
                        int idValue = int.Parse(storedFields.Document(doc)["id"]);
                        float[][] docVector = corpus[idValue];
                        float expected = scoreFunction.Compare(queryVector, docVector, vectorSimilarityFunction);
                        values.AdvanceExact(doc);
                        AssertEquals(expected, values.DoubleValue(), 0.0001);
                    }
                }
            }
        }
    }

    public virtual void TestSumMaxSim()
    {
        float[][] queryVector = CreateMultiVector();
        // docVector has all the token vectors in the query and some random token vectors
        float[][] docVector = new float[queryVector.Length + 4][];
        for (int i = 0; i < queryVector.Length; i++)
        {
            docVector[i] = new float[queryVector[i].Length];
            Array.Copy(queryVector[i], 0, docVector[i], 0, queryVector[i].Length);
        }

        for (int i = queryVector.Length; i < docVector.Length; i++)
        {
            docVector[i] = TestVectorUtil.RandomVector(queryVector[0].Length);
        }

        float score = LateInteractionFloatValuesSource.ScoreFunction.SumMaxSim.Compare(queryVector, docVector, VectorSimilarityFunction.Cosine);
        AssertEquals(queryVector.Length, score, 1E-5);
    }

    private float[][] CreateMultiVector()
    {
        float[][] value = new float[Random().NextInt(3, 5)][];
        for (int i = 0; i < value.Length; i++)
        {
            value[i] = TestVectorUtil.RandomVector(Dimension);
        }

        return value;
    }
}
