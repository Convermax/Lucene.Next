using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TestPhraseQuery : LuceneTestCase
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float SCORE_COMP_THRESH = 1E-6F;
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private PhraseQuery query;
    private static Org.Apache.Lucene.Store.Directory directory;
    public static void BeforeClass()
    {
        directory = NewDirectory();
        Analyzer analyzer = new AnonymousAnalyzer();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, analyzer);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "one two three four five", Field.Store.YES));
        doc.Add(NewTextField("repeated", "this is a repeated field - first part", Field.Store.YES));
        Org.Apache.Lucene.Document.Field repeatedField = NewTextField("repeated", "second part of a repeated field", Field.Store.YES);
        doc.Add(repeatedField);
        doc.Add(NewTextField("palindrome", "one two three two one", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("nonexist", "phrase exist notexist exist found", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("nonexist", "phrase exist notexist exist found", Field.Store.YES));
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = new IndexSearcher(reader);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, false));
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

    public static void AfterClass()
    {
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    public virtual void TestNotCloseEnough()
    {
        query = new PhraseQuery(2, "field", "one", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    public virtual void TestBarelyCloseEnough()
    {
        query = new PhraseQuery(3, "field", "one", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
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
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("exact match", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery("field", "two", "one");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("reverse not exact", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    public virtual void TestSlop1()
    {
        // Ensures slop of 1 works with terms in order.
        query = new PhraseQuery(1, "field", "one", "two");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("in order", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // Ensures slop of 1 does not work for phrases out of order;
        // must be at least 2.
        query = new PhraseQuery(1, "field", "two", "one");
        hits = searcher.Search(query, 1000).scoreDocs;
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
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery(2, "field", "three", "one");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("not sloppy enough", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    /// <summary>
    /// slop is the total number of positional moves allowed to line up a phrase
    /// </summary>
    public virtual void TestMultipleTerms()
    {
        query = new PhraseQuery(2, "field", "one", "three", "five");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("two total moves", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // it takes six moves to match this phrase
        query = new PhraseQuery(5, "field", "five", "three", "one");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("slop of 5 not close enough", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery(6, "field", "five", "three", "one");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("slop of 6 just right", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    public virtual void TestPhraseQueryWithStopAnalyzer()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer stopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(stopAnalyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "the stop words are here", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        // valid exact phrase query
        PhraseQuery query = new PhraseQuery("field", "stop", "words");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestPhraseQueryInConjunctionScorer()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("source", "marketing info", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("contents", "foobar", Field.Store.YES));
        doc.Add(NewTextField("source", "marketing info", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        PhraseQuery phraseQuery = new PhraseQuery("source", "marketing", "info");
        ScoreDoc[] hits = searcher.Search(phraseQuery, 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        QueryUtils.Check(Random(), phraseQuery, searcher);
        TermQuery termQuery = new TermQuery(new Term("contents", "foobar"));
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(termQuery, BooleanClause.Occur.MUST);
        booleanQuery.Add(phraseQuery, BooleanClause.Occur.MUST);
        hits = searcher.Search(booleanQuery.Build(), 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        QueryUtils.Check(Random(), termQuery, searcher);
        reader.Dispose();
        writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("contents", "map entry woo", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("contents", "woo map entry", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("contents", "map foobarword entry woo", Field.Store.YES));
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
        termQuery = new TermQuery(new Term("contents", "woo"));
        phraseQuery = new PhraseQuery("contents", "map", "entry");
        hits = searcher.Search(termQuery, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        hits = searcher.Search(phraseQuery, 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(termQuery, BooleanClause.Occur.MUST);
        booleanQuery.Add(phraseQuery, BooleanClause.Occur.MUST);
        hits = searcher.Search(booleanQuery.Build(), 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(phraseQuery, BooleanClause.Occur.MUST);
        booleanQuery.Add(termQuery, BooleanClause.Occur.MUST);
        hits = searcher.Search(booleanQuery.Build(), 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        QueryUtils.Check(Random(), booleanQuery.Build(), searcher);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSlopScoring()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetSimilarity(new BM25Similarity()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "foo firstname lastname foo", Field.Store.YES));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        doc2.Add(NewTextField("field", "foo firstname zzz lastname foo", Field.Store.YES));
        writer.AddDocument(doc2);
        Org.Apache.Lucene.Document.Document doc3 = new Org.Apache.Lucene.Document.Document();
        doc3.Add(NewTextField("field", "foo firstname zzz yyy lastname foo", Field.Store.YES));
        writer.AddDocument(doc3);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new ClassicSimilarity());
        PhraseQuery query = new PhraseQuery(int.MaxValue, "field", "firstname", "lastname");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        // Make sure that those matches where the terms appear closer to
        // each other get a higher score:
        AssertEquals(1.0, hits[0].score, 0.01);
        AssertEquals(0, hits[0].doc);
        AssertEquals(0.63, hits[1].score, 0.01);
        AssertEquals(1, hits[1].doc);
        AssertEquals(0.47, hits[2].score, 0.01);
        AssertEquals(2, hits[2].doc);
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
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("slop of 100 just right", 1, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        query = new PhraseQuery(99, "repeated", "first", "part", "second", "part");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("slop of 99 not enough", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
    }

    // work on two docs like this: "phrase exist notexist exist found"
    public virtual void TestNonExistingPhrase()
    {
        // phrase without repetitions that exists in 2 docs
        query = new PhraseQuery(2, "nonexist", "phrase", "notexist", "found");
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("phrase without repetitions exists in 2 docs", 2, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // phrase with repetitions that exists in 2 docs
        query = new PhraseQuery(1, "nonexist", "phrase", "exist", "exist");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("phrase with repetitions exists in two docs", 2, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // phrase I with repetitions that does not exist in any doc
        query = new PhraseQuery(1000, "nonexist", "phrase", "notexist", "phrase");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("nonexisting phrase with repetitions does not exist in any doc", 0, hits.Length);
        QueryUtils.Check(Random(), query, searcher);
        // phrase II with repetitions that does not exist in any doc
        query = new PhraseQuery(1000, "nonexist", "phrase", "exist", "exist", "exist");
        hits = searcher.Search(query, 1000).scoreDocs;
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
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("phrase found with exact phrase scorer", 1, hits.Length);
        float score0 = hits[0].score;
        // System.out.println("(exact) field: two three: "+score0);
        QueryUtils.Check(Random(), query, searcher);
        // search on non palyndrome, find phrase with slop 2, though no slop required here.
        // to use sloppy scorer
        query = new PhraseQuery("field", "two", "three");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        float score1 = hits[0].score;
        // System.out.println("(sloppy) field: two three: "+score1);
        AssertEquals("exact scorer and sloppy scorer score the same when slop does not matter", score0, score1, SCORE_COMP_THRESH);
        QueryUtils.Check(Random(), query, searcher);
        // search ordered in palyndrome, find it twice
        query = new PhraseQuery(2, "palindrome", "two", "three"); // must be at least two for both ordered and reversed to match
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score2 = hits[0].score;
        // System.out.println("palindrome: two three: "+score2);
        QueryUtils.Check(Random(), query, searcher);
        // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
        // assertTrue("ordered scores higher in palindrome",score1+SCORE_COMP_THRESH<score2);
        // search reveresed in palyndrome, find it twice
        query = new PhraseQuery(2, "palindrome", "three", "two"); // must be at least two for both ordered and reversed to match
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score3 = hits[0].score;
        // System.out.println("palindrome: three two: "+score3);
        QueryUtils.Check(Random(), query, searcher); // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
    // assertTrue("reversed scores higher in palindrome",score1+SCORE_COMP_THRESH<score3);
    // assertEquals("ordered or reversed does not matter",score2, score3, SCORE_COMP_THRESH);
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
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("phrase found with exact phrase scorer", 1, hits.Length);
        float score0 = hits[0].score;
        // System.out.println("(exact) field: one two three: "+score0);
        QueryUtils.Check(Random(), query, searcher);
        // just make sure no exc:
        searcher.Explain(query, 0);
        // search on non palyndrome, find phrase with slop 3, though no slop required here.
        // slop=4 to use sloppy scorer
        query = new PhraseQuery(4, "field", "one", "two", "three");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        float score1 = hits[0].score;
        // System.out.println("(sloppy) field: one two three: "+score1);
        AssertEquals("exact scorer and sloppy scorer score the same when slop does not matter", score0, score1, SCORE_COMP_THRESH);
        QueryUtils.Check(Random(), query, searcher);
        // search ordered in palyndrome, find it twice
        // slop must be at least four for both ordered and reversed to match
        query = new PhraseQuery(4, "palindrome", "one", "two", "three");
        hits = searcher.Search(query, 1000).scoreDocs;
        // just make sure no exc:
        searcher.Explain(query, 0);
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score2 = hits[0].score;
        // System.out.println("palindrome: one two three: "+score2);
        QueryUtils.Check(Random(), query, searcher);
        // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
        // assertTrue("ordered scores higher in palindrome",score1+SCORE_COMP_THRESH<score2);
        // search reveresed in palyndrome, find it twice
        // must be at least four for both ordered and reversed to match
        query = new PhraseQuery(4, "palindrome", "three", "two", "one");
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("just sloppy enough", 1, hits.Length);
        // float score3 = hits[0].score;
        // System.out.println("palindrome: three two one: "+score3);
        QueryUtils.Check(Random(), query, searcher); // commented out for sloppy-phrase efficiency (issue 736) - see SloppyPhraseScorer.phraseFreq().
    // assertTrue("reversed scores higher in palindrome",score1+SCORE_COMP_THRESH<score3);
    // assertEquals("ordered or reversed does not matter",score2, score3, SCORE_COMP_THRESH);
    }

    // LUCENE-1280
    public virtual void TestEmptyPhraseQuery()
    {
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new PhraseQuery("field", new string[0]), BooleanClause.Occur.MUST);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Token[] tokens = new Token[3];
        tokens[0] = new Token();
        tokens[0].Append("a");
        tokens[0].SetPositionIncrement(1);
        tokens[1] = new Token();
        tokens[1].Append("aa");
        tokens[1].SetPositionIncrement(0);
        tokens[2] = new Token();
        tokens[2].Append("b");
        tokens[2].SetPositionIncrement(1);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(analyzer).SetMergePolicy(NewLogMergePolicy()));
        IList<IList<string>> docs = new List();
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = NewTextField("f", "", Field.Store.NO);
        d.Add(f);
        Random r = Random();
        int NUM_DOCS = AtLeast(10);
        for (int i = 0; i < NUM_DOCS; i++)
        {
            // at night, must be > 4096 so it spans multiple chunks
            int termCount = TEST_NIGHTLY ? AtLeast(4097) : AtLeast(200);
            IList<string> doc = new List();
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
                        if (term.Length() > 0)
                        {
                            break;
                        }
                    }

                    using (TokenStream ts = analyzer.TokenStream("ignore", term))
                    {
                        CharTermAttribute termAttr = ts.AddAttribute(typeof(CharTermAttribute));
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
            for (int j = 0; j < hits.scoreDocs.Length; j++)
            {
                if (hits.scoreDocs[j].doc == docID)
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
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new PhraseQuery(-2, "field", "two", "one");
        }));
    }

    public virtual void TestNegativePosition()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            builder.Add(new Term("field", "two"), -42);
        }));
    }

    public virtual void TestBackwardPositions()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term("field", "one"), 1);
        builder.Add(new Term("field", "two"), 5);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            builder.Add(new Term("field", "three"), 4);
        }));
    }

    internal static string[] DOCS = new string[]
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        string[] docs = ArrayUtil.CopyArray(DOCS);
        Collections.Shuffle(Arrays.AsList(docs), Random());
        foreach (string value in DOCS)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new TextField("f", value, Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        foreach (Query query in DummyArrays.AsList(new PhraseQuery("f", "b", "c"), new PhraseQuery("f", "e", "f"), new PhraseQuery("f", "d", "d")))
        {
            for (int topN = 1; topN <= 2; ++topN)
            {
                TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(topN, int.MaxValue);
                ScoreDoc[] hits1 = searcher.Search(query, collectorManager).scoreDocs;
                collectorManager = new TopScoreDocCollectorManager(topN, 1);
                TopDocs topDocs2 = searcher.Search(query, collectorManager);
                ScoreDoc[] hits2 = topDocs2.scoreDocs;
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
        ImpactsSource mergedImpacts = ExactPhraseMatcher.MergeImpacts(new ImpactsEnum[] { impacts1, impacts2 });
        impacts1.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 12), new Org.Apache.Lucene.Index.Impact(8, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14) } }, new int[] { 110, 945 });
        // Merge with empty impacts
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[0][], new int[0]);
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 12), new Org.Apache.Lucene.Index.Impact(8, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Merge with dummy impacts
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1) } }, new int[] { 5000 });
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 12), new Org.Apache.Lucene.Index.Impact(8, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Merge with dummy impacts that we don't special case
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(int.MaxValue, 2) } }, new int[] { 5000 });
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 12), new Org.Apache.Lucene.Index.Impact(8, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // First level of impacts2 doesn't cover the first level of impacts1
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(2, 10), new Org.Apache.Lucene.Index.Impact(6, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 9), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(7, 13) } }, new int[] { 90, 1000 });
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 12), new Org.Apache.Lucene.Index.Impact(7, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(7, 13) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Second level of impacts2 doesn't cover the first level of impacts1
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(2, 10), new Org.Apache.Lucene.Index.Impact(6, 11) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 9), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(7, 13) } }, new int[] { 150, 900 });
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(2, 10), new Org.Apache.Lucene.Index.Impact(3, 11), new Org.Apache.Lucene.Index.Impact(5, 12), new Org.Apache.Lucene.Index.Impact(6, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(4, 10), new Org.Apache.Lucene.Index.Impact(9, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(1, 1), new Org.Apache.Lucene.Index.Impact(4, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14), new Org.Apache.Lucene.Index.Impact(13, 15) } }, new int[] { 113, 950 });
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(4, 12), new Org.Apache.Lucene.Index.Impact(8, 13) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, 11), new Org.Apache.Lucene.Index.Impact(8, 13), new Org.Apache.Lucene.Index.Impact(12, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        // Make sure negative norms are treated as unsigned
        impacts1.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, -10), new Org.Apache.Lucene.Index.Impact(8, -5) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(5, -15), new Org.Apache.Lucene.Index.Impact(8, -5), new Org.Apache.Lucene.Index.Impact(12, -3) } }, new int[] { 110, 945 });
        impacts2.Reset(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(2, 10), new Org.Apache.Lucene.Index.Impact(12, -4) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 9), new Org.Apache.Lucene.Index.Impact(12, -4), new Org.Apache.Lucene.Index.Impact(20, -1) } }, new int[] { 150, 960 });
        AssertEquals(new Org.Apache.Lucene.Index.Impact[][] { new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(2, 10), new Org.Apache.Lucene.Index.Impact(8, -4) }, new Org.Apache.Lucene.Index.Impact[] { new Org.Apache.Lucene.Index.Impact(3, 10), new Org.Apache.Lucene.Index.Impact(8, -4), new Org.Apache.Lucene.Index.Impact(12, -3) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
    }

    private static void AssertEquals(Org.Apache.Lucene.Index.Impact[][] impacts, int[] docIdUpTo, Impacts actual)
    {
        AssertEquals(impacts.Length, actual.NumLevels());
        for (int i = 0; i < impacts.Length; ++i)
        {
            AssertEquals(docIdUpTo[i], actual.GetDocIdUpTo(i));
            AssertEquals(Arrays.AsList(impacts[i]), actual.GetImpacts(i));
        }
    }

    private class DummyImpactsEnum : ImpactsEnum
    {
        private readonly long cost;
        private Org.Apache.Lucene.Index.Impact[][] impacts;
        private int[] docIdUpTo;
        internal DummyImpactsEnum(long cost)
        {
            this.cost = cost;
        }

        internal virtual void Reset(Org.Apache.Lucene.Index.Impact[][] impacts, int[] docIdUpTo)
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
            public override int NumLevels()
            {
                return this.pclass.impacts.length;
            }

            public override int GetDocIdUpTo(int level)
            {
                return this.pclass.docIdUpTo[level];
            }

            public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
            {
                return DummyArrays.AsList(this.pclass.impacts[level]);
            }

            private readonly DummyImpactsEnum pclass;
            public AnonymousImpacts(DummyImpactsEnum pclass)
            {
                this.pclass = pclass;
            }
        }

        public override int Freq()
        {
            throw new NotSupportedException();
        }

        public override int NextPosition()
        {
            throw new NotSupportedException();
        }

        public override int StartOffset()
        {
            throw new NotSupportedException();
        }

        public override int EndOffset()
        {
            throw new NotSupportedException();
        }

        public override BytesRef GetPayload()
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            throw new NotSupportedException();
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return cost;
        }
    }

    public virtual void TestRandomTopDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = TEST_NIGHTLY ? AtLeast(128 * 8 * 8 * 3) : AtLeast(100); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numTerms = Random().NextInt(1 << Random().NextInt(5));
            string text = IntStream.Range(0, numTerms).MapToObj(((index) => Random().NextBoolean() ? "a" : Random().NextBoolean() ? "b" : "c")).Collect(Collectors.Joining(" "));
            doc.Add(new TextField("foo", text, Store.NO));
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
                TopScoreDocCollectorManager topScoresManager = new TopScoreDocCollectorManager(10, 10); // TOP_SCORES
                TopDocs complete = searcher.Search(query, completeManager);
                TopDocs topScores = searcher.Search(query, topScoresManager);
                CheckHits.CheckEqual(query, complete.scoreDocs, topScores.scoreDocs);
                Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", "b")), Occur.FILTER).Build();
                // COMPLETE
                completeManager = new TopScoreDocCollectorManager(10, int.MaxValue);
                // TOP_SCORES
                topScoresManager = new TopScoreDocCollectorManager(10, 10);
                complete = searcher.Search(filteredQuery, completeManager);
                topScores = searcher.Search(filteredQuery, topScoresManager);
                CheckHits.CheckEqual(query, complete.scoreDocs, topScores.scoreDocs);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNullTerm()
    {
        NullReferenceException e = ExpectThrows(typeof(NullReferenceException), (() => new PhraseQuery.Builder().Add(null)));
        AssertEquals("Cannot add a null term to PhraseQuery", e.GetMessage());
        e = ExpectThrows(typeof(NullReferenceException), (() => new PhraseQuery("field", (BytesRef)(null))));
        AssertEquals("Cannot add a null term to PhraseQuery", e.GetMessage());
        e = ExpectThrows(typeof(NullReferenceException), (() => new PhraseQuery("field", (string)(null))));
        AssertEquals("Cannot add a null term to PhraseQuery", e.GetMessage());
    }
}