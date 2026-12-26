using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestPhraseQuery : LuceneTestCase, IDisposable
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float ScoreCompThresh = 1E-6F;
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private PhraseQuery query;
    private static Directory directory;
    public TestPhraseQuery()
    {
        directory = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, analyzer);
        Document doc = new Document();
        doc.Add(NewTextField("field", "one two three four five", Field.Store.Yes));
        doc.Add(NewTextField("repeated", "this is a repeated field - first part", Field.Store.Yes));
        Field repeatedField = NewTextField("repeated", "second part of a repeated field", Field.Store.Yes);
        doc.Add(repeatedField);
        doc.Add(NewTextField("palindrome", "one two three two one", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewTextField("nonexist", "phrase exist notexist exist found", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewTextField("nonexist", "phrase exist notexist exist found", Field.Store.Yes));
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = new IndexSearcher(reader);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.Whitespace, false));
        }

        public override int GetPositionIncrementGap(string fieldName)
        {
            return 100;
        }
    }

    public override void SetUp()
    {
        base.SetUp();
    }

    public override void Dispose()
    {
        base.Dispose();
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    public virtual void TestNotCloseEnough()
    {
        query = new PhraseQuery(2, "field", "one", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    public virtual void TestBarelyCloseEnough()
    {
        query = new PhraseQuery(3, "field", "one", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    /// <summary>
    /// Ensures slop of 0 works for exact matches, but not reversed
    /// </summary>
    public virtual void TestExact()
    {
        // slop is zero by default
        query = new PhraseQuery("field", "four", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("exact match", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery("field", "two", "one");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("reverse not exact", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    public virtual void TestSlop1()
    {
        // Ensures slop of 1 works with terms in order.
        query = new PhraseQuery(1, "field", "one", "two");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("in order", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // Ensures slop of 1 does not work for phrases out of order;
        // must be at least 2.
        query = new PhraseQuery(1, "field", "two", "one");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("reversed, slop not 2 or more", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    /// <summary>
    /// As long as slop is at least 2, terms can be reversed
    /// </summary>
    public virtual void TestOrderDoesntMatter()
    {
        // must be at least two for reverse order match
        query = new PhraseQuery(2, "field", "two", "one");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery(2, "field", "three", "one");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("not sloppy enough", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    /// <summary>
    /// slop is the total number of positional moves allowed to line up a phrase
    /// </summary>
    public virtual void TestMultipleTerms()
    {
        query = new PhraseQuery(2, "field", "one", "three", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("two total moves", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // it takes six moves to match this phrase
        query = new PhraseQuery(5, "field", "five", "three", "one");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("slop of 5 not close enough", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery(6, "field", "five", "three", "one");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("slop of 6 just right", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    public virtual void TestPhraseQueryWithStopAnalyzer()
    {
        Directory directory = NewDirectory();
        Analyzer stopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true, MockTokenFilter.EnglishStopset);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(stopAnalyzer));
        Document doc = new Document();
        doc.Add(NewTextField("field", "the stop words are here", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // valid exact phrase query
        PhraseQuery query = new PhraseQuery("field", "stop", "words");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestPhraseQueryInConjunctionScorer()
    {
        Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Document doc = new Document();
        doc.Add(NewTextField("source", "marketing info", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewTextField("contents", "foobar", Field.Store.Yes));
        doc.Add(NewTextField("source", "marketing info", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        PhraseQuery phraseQuery = new PhraseQuery("source", "marketing", "info");
        ScoreDoc[] hits = searcher.Search(phraseQuery, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);
        QueryUtils.Check(Random(), phraseQuery, searcher);
        TermQuery termQuery = new TermQuery(new Term("contents", "foobar"));
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(termQuery, Occur.Must);
        booleanQuery.Add(phraseQuery, Occur.Must);
        hits = searcher.Search(booleanQuery.Build(), 1000).ScoreDocs;
        AssertEquals(1, hits.Length);
        QueryUtils.Check(Random(), termQuery, searcher);
        reader.Dispose();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        writer = new RandomIndexWriter(Random(), directory, iwc);
        doc = new Document();
        doc.Add(NewTextField("contents", "map entry woo", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewTextField("contents", "woo map entry", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(NewTextField("contents", "map foobarword entry woo", Field.Store.Yes));
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
        termQuery = new TermQuery(new Term("contents", "woo"));
        phraseQuery = new PhraseQuery("contents", "map", "entry");
        hits = searcher.Search(termQuery, 1000).ScoreDocs;
        AssertEquals(3, hits.Length);
        hits = searcher.Search(phraseQuery, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);
        booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(termQuery, Occur.Must);
        booleanQuery.Add(phraseQuery, Occur.Must);
        hits = searcher.Search(booleanQuery.Build(), 1000).ScoreDocs;
        AssertEquals(2, hits.Length);
        booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(phraseQuery, Occur.Must);
        booleanQuery.Add(termQuery, Occur.Must);
        hits = searcher.Search(booleanQuery.Build(), 1000).ScoreDocs;
        AssertEquals(2, hits.Length);
        QueryUtils.Check(Random(), booleanQuery.Build(), searcher);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSlopScoring()
    {
        Directory directory = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        iwc.Similarity = new BM25Similarity();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("field", "foo firstname lastname foo", Field.Store.Yes));
        writer.AddDocument(doc);
        Document doc2 = new Document();
        doc2.Add(NewTextField("field", "foo firstname zzz lastname foo", Field.Store.Yes));
        writer.AddDocument(doc2);
        Document doc3 = new Document();
        doc3.Add(NewTextField("field", "foo firstname zzz yyy lastname foo", Field.Store.Yes));
        writer.AddDocument(doc3);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.Similarity = new ClassicSimilarity();
        PhraseQuery query = new PhraseQuery(int.MaxValue, "field", "firstname", "lastname");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(3, hits.Length);
        // Make sure that those matches where the terms appear closer to
        // each other get a higher score:
        AssertEquals(1.0, hits[0].Score, 0.01);
        AssertEquals(0, hits[0].Doc);
        AssertEquals(0.63, hits[1].Score, 0.01);
        AssertEquals(1, hits[1].Doc);
        AssertEquals(0.47, hits[2].Score, 0.01);
        AssertEquals(2, hits[2].Doc);
        QueryUtils.Check(Random(), query, searcher);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestToString()
    {
        PhraseQuery q = new PhraseQuery("field", new string[0]);
        AssertEquals("\"\"", q.ToString());
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "hi"), 1);
        q = builder.Build();
        AssertEquals("field:\"? hi\"", q.ToString());
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "hi"), 1);
        builder.Add(new Term("field", "test"), 5);
        // Query "this hi this is a test is"
        q = builder.Build();
        AssertEquals("field:\"? hi ? ? ? test\"", q.ToString());
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "hi"), 1);
        builder.Add(new Term("field", "hello"), 1);
        builder.Add(new Term("field", "test"), 5);
        q = builder.Build();
        AssertEquals("field:\"? hi|hello ? ? ? test\"", q.ToString());
        builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "hi"), 1);
        builder.Add(new Term("field", "hello"), 1);
        builder.Add(new Term("field", "test"), 5);
        builder.SetSlop(5);
        q = builder.Build();
        AssertEquals("field:\"? hi|hello ? ? ? test\"~5", q.ToString());
    }

    public virtual void TestWrappedPhrase()
    {
        query = new PhraseQuery(100, "repeated", "first", "part", "second", "part");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("slop of 100 just right", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery(99, "repeated", "first", "part", "second", "part");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("slop of 99 not enough", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    // work on two docs like this: "phrase exist notexist exist found"
    public virtual void TestNonExistingPhrase()
    {
        // phrase without repetitions that exists in 2 docs
        query = new PhraseQuery(2, "nonexist", "phrase", "notexist", "found");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("phrase without repetitions exists in 2 docs", 2, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // phrase with repetitions that exists in 2 docs
        query = new PhraseQuery(1, "nonexist", "phrase", "exist", "exist");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("phrase with repetitions exists in two docs", 2, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // phrase I with repetitions that does not exist in any doc
        query = new PhraseQuery(1000, "nonexist", "phrase", "notexist", "phrase");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("nonexisting phrase with repetitions does not exist in any doc", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // phrase II with repetitions that does not exist in any doc
        query = new PhraseQuery(1000, "nonexist", "phrase", "exist", "exist", "exist");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("nonexisting phrase with repetitions does not exist in any doc", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    /// <summary>
    /// Working on a 2 fields like this: Field("field", "one two three four five") Field("palindrome",
    /// "one two three two one") Phrase of size 2 occuriong twice, once in order and once in reverse,
    /// because doc is a palyndrome, is counted twice. Also, in this case order in query does not
    /// matter. Also, when an exact match is found, both sloppy scorer and exact scorer scores the
    /// same.
    /// </summary>
    public virtual void TestPalyndrome2()
    {
        // search on non palyndrome, find phrase with no slop, using exact phrase scorer
        // to use exact phrase scorer
        query = new PhraseQuery("field", "two", "three");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("phrase found with exact phrase scorer", 1, hits.Length);
        float score0 = hits[0].Score;
        // System.out.println("(exact) field: two three: "+score0);
        QueryUtils.Check(Random(), query, searcher);
        // search on non palyndrome, find phrase with slop 2, though no slop required here.
        // to use sloppy scorer
        query = new PhraseQuery("field", "two", "three");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        float score1 = hits[0].Score;
        // System.out.println("(sloppy) field: two three: "+score1);
        AssertEquals("exact scorer and sloppy scorer score the same when slop does not matter", score0, score1, ScoreCompThresh);
        QueryUtils.Check(Random(), query, searcher);
        // search ordered in palyndrome, find it twice
        query = new PhraseQuery(2, "palindrome", "two", "three"); // must be at least two for both ordered and reversed to match
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score2 = hits[0].score;
        // System.out.println("palindrome: two three: "+score2);
        QueryUtils.Check(Random(), query, searcher);
        // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
        // assertTrue("ordered scores higher in palindrome",score1+ScoreCompThresh<score2);
        // search reversed in palyndrome, find it twice
        query = new PhraseQuery(2, "palindrome", "three", "two"); // must be at least two for both ordered and reversed to match
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score3 = hits[0].score;
        // System.out.println("palindrome: three two: "+score3);
        QueryUtils.Check(Random(), query, searcher); // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
                                                     // assertTrue("reversed scores higher in palindrome",score1+ScoreCompThresh<score3);
                                                     // assertEquals("ordered or reversed does not matter",score2, score3, ScoreCompThresh);
    }

    /// <summary>
    /// Working on a 2 fields like this: Field("field", "one two three four five") Field("palindrome",
    /// "one two three two one") Phrase of size 3 occuriong twice, once in order and once in reverse,
    /// because doc is a palyndrome, is counted twice. Also, in this case order in query does not
    /// matter. Also, when an exact match is found, both sloppy scorer and exact scorer scores the
    /// same.
    /// </summary>
    public virtual void TestPalyndrome3()
    {
        // search on non palyndrome, find phrase with no slop, using exact phrase scorer
        // slop=0 to use exact phrase scorer
        query = new PhraseQuery(0, "field", "one", "two", "three");
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("phrase found with exact phrase scorer", 1, hits.Length);
        float score0 = hits[0].Score;
        // System.out.println("(exact) field: one two three: "+score0);
        QueryUtils.Check(Random(), query, searcher);
        // just make sure no exc:
        searcher.Explain(query, 0);
        // search on non palyndrome, find phrase with slop 3, though no slop required here.
        // slop=4 to use sloppy scorer
        query = new PhraseQuery(4, "field", "one", "two", "three");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        float score1 = hits[0].Score;
        // System.out.println("(sloppy) field: one two three: "+score1);
        AssertEquals("exact scorer and sloppy scorer score the same when slop does not matter", score0, score1, ScoreCompThresh);
        QueryUtils.Check(Random(), query, searcher);
        // search ordered in palyndrome, find it twice
        // slop must be at least four for both ordered and reversed to match
        query = new PhraseQuery(4, "palindrome", "one", "two", "three");
        hits = searcher.Search(query, 1000).ScoreDocs;
        // just make sure no exc:
        searcher.Explain(query, 0);
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score2 = hits[0].score;
        // System.out.println("palindrome: one two three: "+score2);
        QueryUtils.Check(Random(), query, searcher);
        // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
        // assertTrue("ordered scores higher in palindrome",score1+ScoreCompThresh<score2);
        // search reversed in palyndrome, find it twice
        // must be at least four for both ordered and reversed to match
        query = new PhraseQuery(4, "palindrome", "three", "two", "one");
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score3 = hits[0].score;
        // System.out.println("palindrome: three two one: "+score3);
        QueryUtils.Check(Random(), query, searcher); // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
                                                     // assertTrue("reversed scores higher in palindrome",score1+ScoreCompThresh<score3);
                                                     // assertEquals("ordered or reversed does not matter",score2, score3, ScoreCompThresh);
    }

    // LUCENE-1280
    public virtual void TestEmptyPhraseQuery()
    {
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new PhraseQuery("field", new string[0]), Occur.Must);
        q2.Build().ToString();
    }

    /* test that a single term is rewritten to a term query */
    public virtual void TestRewrite()
    {
        PhraseQuery pq = new PhraseQuery("foo", "bar");
        Query rewritten = pq.Rewrite(searcher);
        AssertTrue(rewritten is TermQuery);
    }

    /// <summary>
    /// Tests PhraseQuery with terms at the same position in the query.
    /// </summary>
    public virtual void TestZeroPosIncr()
    {
        Directory dir = NewDirectory();
        Token[] tokens = new Token[3];
        tokens[0] = new Token();
        tokens[0].Append("a");
        tokens[0].PositionIncrement = 1;
        tokens[1] = new Token();
        tokens[1].Append("aa");
        tokens[1].PositionIncrement = 0;
        tokens[2] = new Token();
        tokens[2].Append("b");
        tokens[2].PositionIncrement = 1;
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new TextField("field", new CannedTokenStream(tokens)));
        writer.AddDocument(doc);
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        // Sanity check; simple "a b" phrase:
        PhraseQuery.Builder pqBuilder = new PhraseQuery.Builder();
        pqBuilder.Add(new Term("field", "a"), 0);
        pqBuilder.Add(new Term("field", "b"), 1);
        AssertEquals(1, searcher.Count(pqBuilder.Build()));
        // Now with "a|aa b"
        pqBuilder = new PhraseQuery.Builder();
        pqBuilder.Add(new Term("field", "a"), 0);
        pqBuilder.Add(new Term("field", "aa"), 0);
        pqBuilder.Add(new Term("field", "b"), 1);
        AssertEquals(1, searcher.Count(pqBuilder.Build()));
        // Now with "a|z b" which should not match; this isn't a MultiPhraseQuery
        pqBuilder = new PhraseQuery.Builder();
        pqBuilder.Add(new Term("field", "a"), 0);
        pqBuilder.Add(new Term("field", "z"), 0);
        pqBuilder.Add(new Term("field", "b"), 1);
        AssertEquals(0, searcher.Count(pqBuilder.Build()));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomPhrases()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        IList<IList<string>> docs = new List<IList<string>>();
        Document d = new Document();
        Field f = NewTextField("f", "", Field.Store.No);
        d.Add(f);
        Random r = Random();
        int NUM_DOCS = AtLeast(10);
        for (int i = 0; i < NUM_DOCS; i++)
        {
            // at night, must be > 4096 so it spans multiple chunks
            int termCount = TestNightly ? AtLeast(4097) : AtLeast(200);
            IList<string> doc = new List<string>();
            StringBuilder sb = new StringBuilder();
            while (doc.Count < termCount)
            {
                if (r.NextInt(5) == 1 || docs.Count == 0)
                {
                    // make new non-empty-string term
                    string term;
                    while (true)
                    {
                        term = TestUtil.RandomUnicodeString(r);
                        if (term.Length > 0)
                        {
                            break;
                        }
                    }

                    using (TokenStream ts = analyzer.GetTokenStream("ignore", term))
                    {
                        ICharTermAttribute termAttr = ts.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
                        ts.Reset();
                        while (ts.IncrementToken())
                        {
                            string text = termAttr.ToString();
                            doc.Add(text);
                            sb.Append(text).Append(' ');
                        }

                        ts.End();
                    }
                }
                else
                {
                    // pick existing sub-phrase
                    IList<string> lastDoc = docs[r.NextInt(docs.Count)];
                    int len = TestUtil.NextInt(r, 1, 10);
                    int start = r.NextInt(lastDoc.Count - len);
                    for (int k = start; k < start + len; k++)
                    {
                        string t = lastDoc[k];
                        doc.Add(t);
                        sb.Append(t).Append(' ');
                    }
                }
            }

            docs.Add(doc);
            f.SetStringValue(sb.ToString());
            w.AddDocument(d);
        }

        IndexReader reader = w.GetReader();
        IndexSearcher s = NewSearcher(reader);
        w.Dispose();
        // now search
        int num = AtLeast(3);
        for (int i = 0; i < num; i++)
        {
            int docID = r.NextInt(docs.Count);
            IList<string> doc = docs[docID];
            int numTerm = TestUtil.NextInt(r, 2, 20);
            int start = r.NextInt(doc.Count - numTerm);
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            StringBuilder sb = new StringBuilder();
            for (int t = start; t < start + numTerm; t++)
            {
                builder.Add(new Term("f", doc[t]), t);
                sb.Append(doc[t]).Append(' ');
            }

            PhraseQuery pq = builder.Build();
            TopDocs hits = s.Search(pq, NUM_DOCS);
            bool found = false;
            for (int j = 0; j < hits.ScoreDocs.Length; j++)
            {
                if (hits.ScoreDocs[j].Doc == docID)
                {
                    found = true;
                    break;
                }
            }

            AssertTrue("phrase '" + sb + "' not found; start=" + start + ", it=" + i + ", expected doc " + docID, found);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNegativeSlop()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new PhraseQuery(-2, "field", "two", "one");
        });
    }

    public virtual void TestNegativePosition()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            builder.Add(new Term("field", "two"), -42);
        });
    }

    public virtual void TestBackwardPositions()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "one"), 1);
        builder.Add(new Term("field", "two"), 5);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            builder.Add(new Term("field", "three"), 4);
        });
    }

    public virtual void TestPhraseQueryMaxTerms()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        int termThreshold = 5;
        builder.SetMaxTerms(termThreshold);
        for (int i = 0; i < termThreshold; i++)
        {
            builder.Add(new Term("field", "one" + i), i);
        }

        ExpectThrows(typeof(ArgumentException), () =>
        {
            builder.Add(new Term("field", "three"), termThreshold);
        });
    }

    private static readonly string[] Docs = new string[]
    {
        "a b c d e f g h",
        "b c b",
        "c d d d e f g b",
        "c b a b c",
        "a a b b c c d d",
        "a b c d a b c d a b c d"
    };
    public virtual void TestTopPhrases()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        string[] docs = ArrayUtil.CopyArray(Docs);
        Collections.Shuffle(Arrays.AsList(docs), Random());
        foreach (string value in Docs)
        {
            Document doc = new Document();
            doc.Add(new TextField("f", value, Field.Store.No));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        foreach (Query query in Arrays.AsList(new PhraseQuery("f", "b", "c"), new PhraseQuery("f", "e", "f"), new PhraseQuery("f", "d", "d")))
        {
            for (int topN = 1; topN <= 2; ++topN)
            {
                TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(topN, int.MaxValue);
                ScoreDoc[] hits1 = searcher.Search(query, collectorManager).ScoreDocs;
                collectorManager = new TopScoreDocCollectorManager(topN, 1);
                TopDocs topDocs2 = searcher.Search(query, collectorManager);
                ScoreDoc[] hits2 = topDocs2.ScoreDocs;
                AssertTrue("" + query, hits1.Length > 0);
                CheckHits.CheckEqual(query, hits1, hits2);
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeImpacts()
    {
        DummyImpactsEnum impacts1 = new DummyImpactsEnum(1000);
        DummyImpactsEnum impacts2 = new DummyImpactsEnum(2000);
        IImpactsSource mergedImpacts = ExactPhraseMatcher.MergeImpacts(new ImpactsEnum[] { impacts1, impacts2 });
        impacts1.Reset(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(5, 12), new Impact(8, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14) } }, new int[] { 110, 945 });
        // Merge with empty impacts
        impacts2.Reset(new Impact[0][], new int[0]);
        AssertEquals(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(5, 12), new Impact(8, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Merge with dummy impacts
        impacts2.Reset(new Impact[][] { new Impact[] { new Impact(int.MaxValue, 1) } }, new int[] { 5000 });
        AssertEquals(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(5, 12), new Impact(8, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Merge with dummy impacts that we don't special case
        impacts2.Reset(new Impact[][] { new Impact[] { new Impact(int.MaxValue, 2) } }, new int[] { 5000 });
        AssertEquals(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(5, 12), new Impact(8, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // First level of impacts2 doesn't cover the first level of impacts1
        impacts2.Reset(new Impact[][] { new Impact[] { new Impact(2, 10), new Impact(6, 13) }, new Impact[] { new Impact(3, 9), new Impact(5, 11), new Impact(7, 13) } }, new int[] { 90, 1000 });
        AssertEquals(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(5, 12), new Impact(7, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(7, 13) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Second level of impacts2 doesn't cover the first level of impacts1
        impacts2.Reset(new Impact[][] { new Impact[] { new Impact(2, 10), new Impact(6, 11) }, new Impact[] { new Impact(3, 9), new Impact(5, 11), new Impact(7, 13) } }, new int[] { 150, 900 });
        AssertEquals(new Impact[][] { new Impact[] { new Impact(2, 10), new Impact(3, 11), new Impact(5, 12), new Impact(6, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        impacts2.Reset(new Impact[][] { new Impact[] { new Impact(4, 10), new Impact(9, 13) }, new Impact[] { new Impact(1, 1), new Impact(4, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14), new Impact(13, 15) } }, new int[] { 113, 950 });
        AssertEquals(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(4, 12), new Impact(8, 13) }, new Impact[] { new Impact(3, 10), new Impact(5, 11), new Impact(8, 13), new Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Make sure negative norms are treated as unsigned
        impacts1.Reset(new Impact[][] { new Impact[] { new Impact(3, 10), new Impact(5, -10), new Impact(8, -5) }, new Impact[] { new Impact(3, 10), new Impact(5, -15), new Impact(8, -5), new Impact(12, -3) } }, new int[] { 110, 945 });
        impacts2.Reset(new Impact[][] { new Impact[] { new Impact(2, 10), new Impact(12, -4) }, new Impact[] { new Impact(3, 9), new Impact(12, -4), new Impact(20, -1) } }, new int[] { 150, 960 });
        AssertEquals(new Impact[][] { new Impact[] { new Impact(2, 10), new Impact(8, -4) }, new Impact[] { new Impact(3, 10), new Impact(8, -4), new Impact(12, -3) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
    }

    private static void AssertEquals(Impact[][] impacts, int[] docIdUpTo, Impacts actual)
    {
        AssertEquals(impacts.Length, actual.NumLevels);
        for (int i = 0; i < impacts.Length; ++i)
        {
            AssertEquals(docIdUpTo[i], actual.GetDocIdUpTo(i));
            AssertEquals(Arrays.AsList(impacts[i]), CopyOf(actual.GetImpacts(i)));
        }
    }

    private static IList<Impact> CopyOf(FreqAndNormBuffer buffer)
    {
        IList<Impact> copy = new List<Impact>();
        for (int i = 0; i < buffer.Size; ++i)
        {
            copy.Add(new Impact(buffer.Freqs[i], buffer.Norms[i]));
        }

        return copy;
    }

    private class DummyImpactsEnum : ImpactsEnum
    {
        private readonly long cost;
        private Impact[][] impacts;
        private int[] docIdUpTo;
        internal DummyImpactsEnum(long cost)
        {
            this.cost = cost;
        }

        internal virtual void Reset(Impact[][] impacts, int[] docIdUpTo)
        {
            this.impacts = impacts;
            this.docIdUpTo = docIdUpTo;
        }

        public override void AdvanceShallow(int target)
        {
            throw new NotSupportedException();
        }

        public override Impacts GetImpacts()
        {
            return new AnonymousImpacts(this);
        }

        private sealed class AnonymousImpacts : Impacts
        {
            public override int NumLevels => this.pclass.impacts.Length;

            public override int GetDocIdUpTo(int level)
            {
                return this.pclass.docIdUpTo[level];
            }

            public override FreqAndNormBuffer GetImpacts(int level)
            {
                FreqAndNormBuffer buffer = new FreqAndNormBuffer();
                Arrays.Stream(this.pclass.impacts[level]).ForEach((impact) => buffer.Add(impact.Freq, impact.Norm));
                return buffer;
            }

            private readonly DummyImpactsEnum pclass;
            public AnonymousImpacts(DummyImpactsEnum pclass)
            {
                this.pclass = pclass;
            }
        }

        public override int Freq
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int NextPosition()
        {
            throw new NotSupportedException();
        }

        public override int StartOffset
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int EndOffset
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override BytesRef GetPayload()
        {
            throw new NotSupportedException();
        }

        public override int DocID
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost => cost;
    }

    public virtual void TestRandomTopDocs()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = TestNightly ? AtLeast(128 * 8 * 8 * 3) : AtLeast(100); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            int numTerms = Random().NextInt(1 << Random().NextInt(5));
            string text = IntStream.Range(0, numTerms).MapToObj((_) => Random().NextBoolean() ? "a" : Random().NextBoolean() ? "b" : "c").Collect(Collectors.Joining(" "));
            doc.Add(new TextField("foo", text, Field.Store.No));
            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        foreach (string firstTerm in new string[]
        {
            "a",
            "b",
            "c"
        }

        )
        {
            foreach (string secondTerm in new string[]
            {
                "a",
                "b",
                "c"
            }

            )
            {
                Query query = new PhraseQuery("foo", NewBytesRef(firstTerm), NewBytesRef(secondTerm));
                TopScoreDocCollectorManager completeManager = new TopScoreDocCollectorManager(10, int.MaxValue); // COMPLETE
                TopScoreDocCollectorManager topScoresManager = new TopScoreDocCollectorManager(10, 10); // TopScores
                TopDocs complete = searcher.Search(query, completeManager);
                TopDocs topScores = searcher.Search(query, topScoresManager);
                CheckHits.CheckEqual(query, complete.ScoreDocs, topScores.ScoreDocs);
                Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.Must).Add(new TermQuery(new Term("foo", "b")), Occur.Filter).Build();
                // COMPLETE
                completeManager = new TopScoreDocCollectorManager(10, int.MaxValue);
                // TopScores
                topScoresManager = new TopScoreDocCollectorManager(10, 10);
                complete = searcher.Search(filteredQuery, completeManager);
                topScores = searcher.Search(filteredQuery, topScoresManager);
                CheckHits.CheckEqual(query, complete.ScoreDocs, topScores.ScoreDocs);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNullTerm()
    {
        NullReferenceException e = ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => new PhraseQuery.Builder().Add(null));
        AssertEquals("Cannot add a null term to PhraseQuery", e.GetMessage());
        e = ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => new PhraseQuery("field", (BytesRef)null));
        AssertEquals("Cannot add a null term to PhraseQuery", e.GetMessage());
        e = ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => new PhraseQuery("field", (string)null));
        AssertEquals("Cannot add a null term to PhraseQuery", e.GetMessage());
    }
}
