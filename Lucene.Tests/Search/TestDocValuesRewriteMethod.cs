using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

public class TestDocValuesRewriteMethod : LuceneTestCase
{
    protected IndexSearcher searcher;
    private IndexReader reader;
    private Directory dir;
    protected string fieldName;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        fieldName = Random().NextBoolean() ? "field" : ""; // sometimes use an empty string as field name
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 50, 1000);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        IList<string> terms = new List<string>();
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.No));
            int numTerms = Random().NextInt(4);
            for (int j = 0; j < numTerms; j++)
            {
                string s = TestUtil.RandomUnicodeString(Random());
                doc.Add(NewStringField(fieldName, s, Field.Store.No));
                doc.Add(new SortedSetDocValuesField(fieldName, new BytesRef(s)));
                doc.Add(SortedSetDocValuesField.IndexedField(fieldName + "_with-skip", new BytesRef(s)));
                terms.Add(s);
            }

            writer.AddDocument(doc);
        }

        if (Verbose)
        {
            // utf16 order
            Collections.Sort(terms);
            JavaSystem.Out.Println("UTF16 order:");
            foreach (string s in terms)
            {
                JavaSystem.Out.Println("  " + UnicodeUtil.ToHexString(s) + " " + s);
            }
        }

        int numDeletions = Random().NextInt(num / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            writer.DeleteDocuments(new Term("id", Convert.ToString(Random().NextInt(num))));
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// test a bunch of random regular expressions
    /// </summary>
    public virtual void TestRegexps()
    {
        int num = AtLeast(1000);
        for (int i = 0; i < num; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: regexp=" + reg);
            }

            AssertSame(reg);
        }
    }

    /// <summary>
    /// check that the # of hits is the same as if the query is run against the inverted index
    /// </summary>
    protected virtual void AssertSame(string regexp)
    {
        RegexpQuery docValues = new RegexpQuery(new Term(fieldName, regexp), RegExp.None, 0, (_) => null, new DocValuesRewriteMethod());
        RegexpQuery docValuesWithSkip = new RegexpQuery(new Term(fieldName + "_with-skip", regexp), RegExp.None, 0, (_) => null, new DocValuesRewriteMethod());
        RegexpQuery inverted = new RegexpQuery(new Term(fieldName, regexp), RegExp.None);
        TopDocs invertedDocs = searcher.Search(inverted, 25);
        TopDocs docValuesDocs = searcher.Search(docValues, 25);
        TopDocs docValuesWithSkipDocs = searcher.Search(docValuesWithSkip, 25);
        CheckHits.CheckEqual(inverted, invertedDocs.ScoreDocs, docValuesDocs.ScoreDocs);
        CheckHits.CheckEqual(inverted, invertedDocs.ScoreDocs, docValuesWithSkipDocs.ScoreDocs);
    }

    public virtual void TestEquals()
    {
        {
            RegexpQuery a1 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.None);
            RegexpQuery a2 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.None);
            RegexpQuery b = new RegexpQuery(new Term(fieldName, "[bB]"), RegExp.None);
            AssertEquals(a1, a2);
            AssertFalse(a1.Equals(b));
        }

        {
            RegexpQuery a1 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.None, 0, (_) => null, new DocValuesRewriteMethod());
            RegexpQuery a2 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.None, 0, (_) => null, new DocValuesRewriteMethod());
            RegexpQuery b = new RegexpQuery(new Term(fieldName, "[bB]"), RegExp.None, 0, (_) => null, new DocValuesRewriteMethod());
            AssertEquals(a1, a2);
            AssertFalse(a1.Equals(b));
            QueryUtils.Check(a1);
        }
    }

    // Ahead of Java: #13140
    /// <summary>
    /// A visitor of the rewritten query sees which terms it matches
    /// </summary>
    public virtual void TestVisitor()
    {
        RegexpQuery query = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.None, 0, (_) => null, new DocValuesRewriteMethod());
        CountingVisitor visitor = new CountingVisitor();
        searcher.Rewrite(query).Visit(visitor);
        AssertEquals(1, visitor.automata);
    }

    private sealed class CountingVisitor : QueryVisitor
    {
        internal int automata;

        public override void ConsumeTermsMatching(Query query, string field, Func<IByteRunnable> automaton)
        {
            automata++;
        }
    }
}
