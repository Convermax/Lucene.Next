using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Tests.Search;

public abstract class BaseExplanationTestCase : LuceneTestCase
{
    protected static IndexSearcher searcher;
    protected static IndexReader reader;
    protected static Directory directory;
    protected static Analyzer analyzer;
    public static readonly string Key = "KEY";
    // boost on this field is the same as the iterator for the doc
    public static readonly string FieldName = "field";
    // same contents, but no field boost
    public static readonly string Altfield = "alt";

    [AfterClass]
    public static void AfterClassTestExplanations()
    {
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
        analyzer.Dispose();
        analyzer = null;
    }

    [BeforeClass]
    public static void BeforeClassTestExplanations()
    {
        directory = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc))
        {
            for (int i = 0; i < docFields.Length; i++)
            {
                writer.AddDocument(CreateDoc(i));
            }

            reader = writer.GetReader();
            searcher = NewSearcher(reader);
        }
    }

    public static Document CreateDoc(int index)
    {
        Document doc = new Document();
        doc.Add(NewStringField(Key, "" + index, Field.Store.No));
        doc.Add(new SortedDocValuesField(Key, new BytesRef("" + index)));
        Field f = NewTextField(FieldName, docFields[index], Field.Store.No);
        doc.Add(f);
        doc.Add(NewTextField(Altfield, docFields[index], Field.Store.No));
        return doc;
    }

    protected static readonly string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3 zz",
        "w1 xx w2 yy w3",
        "w1 w3 xx w2 yy w3 zz"
    };
    /// <summary>
    /// check the expDocNrs match and have scores that match the explanations. Query may be randomly
    /// wrapped in a BooleanQuery with a term that matches no documents.
    /// </summary>
    public virtual void Qtest(Query q, int[] expDocNrs)
    {
        if (Random().NextBoolean())
        {
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(q, Occur.Should);
            bq.Add(new TermQuery(new Term("NEVER", "MATCH")), Occur.Should);
            q = bq.Build();
        }

        CheckHits.CheckHitCollector(Random(), q, FieldName, searcher, expDocNrs);
    }

    /// <summary>
    /// Tests a query using qtest after wrapping it with both optB and reqB
    /// </summary>
    /// <remarks>
    /// @see#qtest
    /// @see#reqB
    /// @see#optB
    /// </remarks>
    public virtual void Bqtest(Query q, int[] expDocNrs)
    {
        Qtest(ReqB(q), expDocNrs);
        Qtest(OptB(q), expDocNrs);
    }

    /// <summary>
    /// Convenience subclass of TermsQuery
    /// </summary>
    protected virtual Query MatchTheseItems(int[] terms)
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        foreach (int term in terms)
        {
            query.Add(new BooleanClause(new TermQuery(new Term(Key, "" + term)), Occur.Should));
        }

        return query.Build();
    }

    /// <summary>
    /// helper for generating MultiPhraseQueries
    /// </summary>
    public static Term[] Ta(string[] s)
    {
        Term[] t = new Term[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            t[i] = new Term(FieldName, s[i]);
        }

        return t;
    }

    /// <summary>
    /// MACRO: Wraps a Query in a BooleanQuery so that it is optional, along with a second prohibited
    /// clause which will never match anything
    /// </summary>
    public virtual Query OptB(Query q)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(q, Occur.Should);
        bq.Add(new TermQuery(new Term("NEVER", "MATCH")), Occur.MustNot);
        return bq.Build();
    }

    /// <summary>
    /// MACRO: Wraps a Query in a BooleanQuery so that it is required, along with a second optional
    /// clause which will match everything
    /// </summary>
    public virtual Query ReqB(Query q)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(q, Occur.Must);
        bq.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        return bq.Build();
    }
}
