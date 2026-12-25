using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestDoubleValuesSourceRescorer : LuceneTestCase
{
    private static readonly string IdField = "id";
    private static readonly string DocValField = "docVal";
    private static readonly string DocValStoredField = "storedDocVal";
    private readonly DoubleValuesSource doubleValuesSource = DoubleValuesSource.FromIntField(DocValField);
    private readonly DoubleValuesSourceRescorer rescorer;

    public TestDoubleValuesSourceRescorer()
    {
        rescorer = new AnonymousDoubleValuesSourceRescorer(doubleValuesSource);
    }

    private sealed class AnonymousDoubleValuesSourceRescorer : DoubleValuesSourceRescorer
    {
        public AnonymousDoubleValuesSourceRescorer(DoubleValuesSource valuesSource) : base(valuesSource)
        {
        }

        protected override float Combine(float firstPassScore, bool valuePresent, double sourceValue)
        {
            return valuePresent ? (float)sourceValue : 0F;
        }
    }

    private static readonly IList<string> dictionary = Arrays.AsList("river", "quick", "brown", "fox", "jumped", "lazy", "fence", "wizard", "of", "a", "an", "the", "cookie", "golf", "golden", "tennis", "boy", "plays", "likes", "wants");
    internal virtual string RandomSentence()
    {
        int length = Random().NextInt(3, 10);
        StringBuilder sentence = new StringBuilder();
        for (int i = 0; i < length; i++)
        {
            sentence.Append(dictionary[Random().NextInt(dictionary.Count - 1)] + " ");
        }

        return sentence.ToString();
    }

    private void PublishDocs(int numDocs, string fieldName, bool indexDocValues, Directory dir)
    {
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        for (int i = 0; i < numDocs; i++)
        {
            Document d = new Document();
            d.Add(NewStringField(IdField, Convert.ToString(i), Field.Store.Yes));
            d.Add(NewTextField(fieldName, RandomSentence(), Field.Store.No));
            if (indexDocValues)
            {
                int val = i + 100;
                d.Add(new NumericDocValuesField(DocValField, val));
                d.Add(NewStringField(DocValStoredField, Convert.ToString(val), Field.Store.Yes));
            }

            w.AddDocument(d);
        }

        w.Dispose();
    }

    public virtual void TestBasic()
    {
        using (Directory dir = NewDirectory())
        {
            PublishDocs(Random().NextInt(50, 100), "title", true, dir);
            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher s = new IndexSearcher(r);
                TermQuery query = new TermQuery(new Term("title", dictionary[Random().NextInt(dictionary.Count - 1)]));
                TopDocs queryHits = s.Search(query, 50);
                TopDocs rescoredHits = rescorer.Rescore(s, queryHits, 15);
                AssertTrue(rescoredHits.ScoreDocs.Length <= 15);
                AssertEquals(queryHits.TotalHits, rescoredHits.TotalHits);
                for (int i = 1; i < rescoredHits.ScoreDocs.Length; i++)
                {
                    AssertTrue(rescoredHits.ScoreDocs[i - 1].Score > rescoredHits.ScoreDocs[i].Score);
                }

                foreach (ScoreDoc hit in rescoredHits.ScoreDocs)
                {
                    AssertEquals(s.GetStoredFields().GetDocument(hit.Doc)[DocValStoredField], Convert.ToString((int)hit.Score));
                }

                int doc = rescoredHits.ScoreDocs[0].Doc;
                Explanation e = rescorer.Explain(s, s.Explain(query, doc), doc);
                string msg = e.ToString();
                AssertTrue(msg.Contains("combined score from firstPass and DoubleValuesSource"));
                AssertTrue(msg.Contains(GetType().ToString()));
                AssertTrue(msg.Contains("first pass score"));
                AssertTrue(msg.Contains("value from DoubleValuesSource"));
            }
        }
    }

    public virtual void TestSubsetAndIdempotency()
    {
        using (Directory dir = NewDirectory())
        {
            PublishDocs(Random().NextInt(60, 200), "title", true, dir);
            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher s = new IndexSearcher(r);
                TermQuery query = new TermQuery(new Term("title", dictionary[Random().NextInt(dictionary.Count - 1)]));
                TopDocs queryHits = s.Search(query, 50);
                TopDocs rescoredHits1 = rescorer.Rescore(s, queryHits, 15);
                int hits1Len = rescoredHits1.ScoreDocs.Length;
                int hit2N = Math.Max(hits1Len / 2, 1);
                TopDocs rescoredHits2 = rescorer.Rescore(s, queryHits, hit2N);
                AssertEquals(hit2N, rescoredHits2.ScoreDocs.Length);
                for (int i = 0; i < hit2N; i++)
                {
                    AssertEquals(rescoredHits1.ScoreDocs[i].Doc, rescoredHits2.ScoreDocs[i].Doc);
                    AssertEquals(rescoredHits1.ScoreDocs[i].Score, rescoredHits2.ScoreDocs[i].Score, 1E-5);
                }
            }
        }
    }

    public virtual void TestMissingValues()
    {
        using (Directory dir = NewDirectory())
        {
            PublishDocs(Random().NextInt(60, 200), "title", false, dir);
            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher s = new IndexSearcher(r);
                TermQuery query = new TermQuery(new Term("title", dictionary[Random().NextInt(dictionary.Count - 1)]));
                TopDocs queryHits = s.Search(query, 50);
                TopDocs rescoredHits = rescorer.Rescore(s, queryHits, 15);
                AssertTrue(rescoredHits.ScoreDocs.Length <= 15);
                AssertEquals(queryHits.TotalHits, rescoredHits.TotalHits);
                for (int i = 0; i < rescoredHits.ScoreDocs.Length; i++)
                {
                    AssertEquals(rescoredHits.ScoreDocs[i].Score, 0F, 1E-5);
                    if (i > 0)
                    {
                        AssertTrue(rescoredHits.ScoreDocs[i - 1].Doc < rescoredHits.ScoreDocs[i].Doc);
                    }
                }

                int doc = rescoredHits.ScoreDocs[0].Doc;
                Explanation e = rescorer.Explain(s, s.Explain(query, doc), doc);
                string msg = e.ToString();
                AssertTrue(msg.Contains("combined score from firstPass and DoubleValuesSource"));
                AssertTrue(msg.Contains(GetType().ToString()));
                AssertTrue(msg.Contains("first pass score"));
                AssertTrue(msg.Contains("no value in DoubleValuesSource"));
            }
        }
    }
}
