using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestSortRescorer : LuceneTestCase
{
    internal IndexSearcher searcher;
    internal DirectoryReader reader;
    internal Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Similarity = new ClassicSimilarity();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        doc.Add(NewTextField("body", "some contents and more contents", Field.Store.No));
        doc.Add(new NumericDocValuesField("popularity", 5));
        iw.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "2", Field.Store.Yes));
        doc.Add(NewTextField("body", "another document with different contents", Field.Store.No));
        doc.Add(new NumericDocValuesField("popularity", 20));
        iw.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "3", Field.Store.Yes));
        doc.Add(NewTextField("body", "crappy contents", Field.Store.No));
        doc.Add(new NumericDocValuesField("popularity", 2));
        iw.AddDocument(doc);
        reader = iw.GetReader();
        searcher = new IndexSearcher(reader);
        // TODO: fix this test to not be so flaky and use newSearcher
        searcher.Similarity = new ClassicSimilarity();
        iw.Dispose();
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestBasic()
    {
        // create a sort field and sort by it (reverse order)
        Query query = new TermQuery(new Term("body", "contents"));
        IndexReader r = searcher.IndexReader;
        // Just first pass query
        TopDocs hits = searcher.Search(query, 10);
        AssertEquals(3, hits.TotalHits.Value);
        AssertEquals("3", r.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", r.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        AssertEquals("2", r.GetStoredFields().GetDocument(hits.ScoreDocs[2].Doc)["id"]);
        // Now, rescore:
        Sort sort = new Sort(new SortField("popularity", SortFieldType.Int, true));
        Rescorer rescorer = new SortRescorer(sort);
        hits = rescorer.Rescore(searcher, hits, 10);
        AssertEquals(3, hits.TotalHits.Value);
        AssertEquals("2", r.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", r.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        AssertEquals("3", r.GetStoredFields().GetDocument(hits.ScoreDocs[2].Doc)["id"]);
        string expl = rescorer.Explain(searcher, searcher.Explain(query, hits.ScoreDocs[0].Doc), hits.ScoreDocs[0].Doc).ToString();
        // Confirm the explanation breaks out the individual
        // sort fields:
        AssertTrue(expl, expl.Contains("= sort field <int: \"popularity\">! value=20"));
        // Confirm the explanation includes first pass details:
        AssertTrue(expl.Contains("= first pass score"));
        AssertTrue(expl.Contains("body:contents in"));
    }

    public virtual void TestDoubleValuesSourceSort()
    {
        // create a sort field and sort by it (reverse order)
        Query query = new TermQuery(new Term("body", "contents"));
        IndexReader r = searcher.IndexReader;
        // Just first pass query
        TopDocs hits = searcher.Search(query, 10);
        AssertEquals(3, hits.TotalHits.Value);
        AssertEquals("3", r.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", r.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        AssertEquals("2", r.GetStoredFields().GetDocument(hits.ScoreDocs[2].Doc)["id"]);
        DoubleValuesSource source = DoubleValuesSource.FromLongField("popularity");
        // Now, rescore:
        Sort sort = new Sort(source.GetSortField(true));
        Rescorer rescorer = new SortRescorer(sort);
        hits = rescorer.Rescore(searcher, hits, 10);
        AssertEquals(3, hits.TotalHits.Value);
        AssertEquals("2", r.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", r.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        AssertEquals("3", r.GetStoredFields().GetDocument(hits.ScoreDocs[2].Doc)["id"]);
        string expl = rescorer.Explain(searcher, searcher.Explain(query, hits.ScoreDocs[0].Doc), hits.ScoreDocs[0].Doc).ToString();
        // Confirm the explanation breaks out the individual
        // sort fields:
        AssertTrue(expl, expl.Contains("= sort field <double(popularity)>! value=20.0"));
        // Confirm the explanation includes first pass details:
        AssertTrue(expl.Contains("= first pass score"));
        AssertTrue(expl.Contains("body:contents in"));
    }

    public virtual void TestRandom()
    {
        Directory dir = NewDirectory();
        int numDocs = AtLeast(1000);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int[] idToNum = new int[numDocs];
        int maxValue = TestUtil.NextInt(Random(), 10, 1000000);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            int numTokens = TestUtil.NextInt(Random(), 1, 10);
            StringBuilder b = new StringBuilder();
            for (int j = 0; j < numTokens; j++)
            {
                b.Append("a ");
            }

            doc.Add(NewTextField("field", b.ToString(), Field.Store.No));
            idToNum[i] = Random().NextInt(maxValue);
            doc.Add(new NumericDocValuesField("num", idToNum[i]));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int numHits = TestUtil.NextInt(Random(), 1, numDocs);
        bool reverse = Random().NextBoolean();
        TopDocs hits = s.Search(new TermQuery(new Term("field", "a")), numHits);
        Rescorer rescorer = new SortRescorer(new Sort(new SortField("num", SortFieldType.Int, reverse)));
        TopDocs hits2 = rescorer.Rescore(s, hits, numHits);
        int[] expected = new int[numHits];
        for (int i = 0; i < numHits; i++)
        {
            expected[i] = hits.ScoreDocs[i].Doc;
        }

        int reverseInt = reverse ? -1 : 1;
        Arrays.Sort(expected, new AnonymousIComparer(reverseInt, r, idToNum));
        int[] rescored = hits2.ScoreDocs.Select(d => d.Doc).ToArray();
        AssertArrayEquals(expected, rescored);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIComparer : IComparer<int>
    {
        private int reverseInt;
        private IndexReader r;
        private int[] idToNum;

        public AnonymousIComparer(int reverseInt, IndexReader r, int[] idToNum)
        {
            this.reverseInt = reverseInt;
            this.r = r;
            this.idToNum = idToNum;
        }

        public int Compare(int a, int b)
        {
            try
            {
                int av = idToNum[int.Parse(r.GetStoredFields().GetDocument(a)["id"])];
                int bv = idToNum[int.Parse(r.GetStoredFields().GetDocument(b)["id"])];
                if (av < bv)
                {
                    return -reverseInt;
                }
                else if (bv < av)
                {
                    return reverseInt;
                }
                else
                {
                    // Tie break by docID
                    return a - b;
                }
            }
            catch (IOException ioe)
            {
                throw new Exception(nameof(IOException), ioe);
            }
        }
    }
}
