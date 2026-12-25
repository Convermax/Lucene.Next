using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Shingle;

public class TestShingleAnalyzerWrapper : BaseTokenStreamTestCase
{
    private Analyzer analyzer;
    private IndexSearcher searcher;
    private IndexReader reader;
    private Directory directory;
    /// <summary>
    /// Set up a new index in RAM with three test phrases and the supplied Analyzer.
    /// </summary>
    /// <exception cref = "Exception">if an error occurs with index writer or searcher</exception>
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), 2);
        directory = NewDirectory();
        IndexWriter writer = new IndexWriter(directory, new IndexWriterConfig(analyzer));
        Document doc;
        doc = new Document();
        doc.Add(new TextField("content", "please divide this sentence into shingles", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new TextField("content", "just another test sentence", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new TextField("content", "a sentence which contains no test", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Dispose();
        reader = DirectoryReader.Open(directory);
        searcher = NewSearcher(reader);
    }

    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        analyzer.Dispose();
        base.Dispose();
    }

    protected virtual void CompareRanks(ScoreDoc[] hits, int[] ranks)
    {
        AssertEquals(ranks.Length, hits.Length);
        for (int i = 0; i < ranks.Length; i++)
        {
            AssertEquals(ranks[i], hits[i].Doc);
        }
    }

    /*
     * This shows how to construct a phrase query containing shingles.
     */
    public virtual void TestShingleAnalyzerWrapperPhraseQuery()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        using (TokenStream ts = analyzer.GetTokenStream("content", "this sentence"))
        {
            int j = -1;
            IPositionIncrementAttribute posIncrAtt = ts.AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
            ICharTermAttribute termAtt = ts.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            ts.Reset();
            while (ts.IncrementToken())
            {
                j += posIncrAtt.PositionIncrement;
                string termText = termAtt.ToString();
                builder.Add(new Term("content", termText), j);
            }

            ts.End();
        }

        PhraseQuery q = builder.Build();
        ScoreDoc[] hits = searcher.Search(q, 1000).ScoreDocs;
        int[] ranks = new int[]
        {
            0
        };
        CompareRanks(hits, ranks);
    }

    /*
     * How to construct a boolean query with shingles. A query like this will
     * implicitly score those documents higher that contain the words in the query
     * in the right order and adjacent to each other.
     */
    public virtual void TestShingleAnalyzerWrapperBooleanQuery()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        using (TokenStream ts = analyzer.GetTokenStream("content", "test sentence"))
        {
            ICharTermAttribute termAtt = ts.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            ts.Reset();
            while (ts.IncrementToken())
            {
                string termText = termAtt.ToString();
                q.Add(new TermQuery(new Term("content", termText)), Occur.Should);
            }

            ts.End();
        }

        ScoreDoc[] hits = searcher.Search(q.Build(), 1000).ScoreDocs;
        int[] ranks = new int[]
        {
            1,
            2,
            0
        };
        CompareRanks(hits, ranks);
    }

    public virtual void TestReusableTokenStream()
    {
        Analyzer a = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), 2);
        AssertAnalyzesTo(a, "please divide into shingles", new string[] { "please", "please divide", "divide", "divide into", "into", "into shingles", "shingles" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 6, 13, 13, 18, 18, 27, 27 }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        AssertAnalyzesTo(a, "divide me up again", new string[] { "divide", "divide me", "me", "me up", "up", "up again", "again" }, new int[] { 0, 0, 7, 7, 10, 10, 13 }, new int[] { 6, 9, 9, 12, 12, 18, 18 }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestNonDefaultMinShingleSize()
    {
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), 3, 4);
        AssertAnalyzesTo(analyzer, "please divide this sentence into shingles", new string[] { "please", "please divide this", "please divide this sentence", "divide", "divide this sentence", "divide this sentence into", "this", "this sentence into", "this sentence into shingles", "sentence", "sentence into shingles", "into", "shingles" }, new int[] { 0, 0, 0, 7, 7, 7, 14, 14, 14, 19, 19, 28, 33 }, new int[] { 6, 18, 27, 13, 27, 32, 18, 32, 41, 27, 41, 32, 41 }, new int[] { 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 1, 1 });
        analyzer.Dispose();
        analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), 3, 4, ShingleFilter.DefaultTokenSeparator, false, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide this sentence into shingles", new string[] { "please divide this", "please divide this sentence", "divide this sentence", "divide this sentence into", "this sentence into", "this sentence into shingles", "sentence into shingles" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 18, 27, 27, 32, 32, 41, 41 }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        analyzer.Dispose();
    }

    public virtual void TestNonDefaultMinAndSameMaxShingleSize()
    {
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), 3, 3);
        AssertAnalyzesTo(analyzer, "please divide this sentence into shingles", new string[] { "please", "please divide this", "divide", "divide this sentence", "this", "this sentence into", "sentence", "sentence into shingles", "into", "shingles" }, new int[] { 0, 0, 7, 7, 14, 14, 19, 19, 28, 33 }, new int[] { 6, 18, 13, 27, 18, 32, 27, 41, 32, 41 }, new int[] { 1, 0, 1, 0, 1, 0, 1, 0, 1, 1 });
        analyzer.Dispose();
        analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), 3, 3, ShingleFilter.DefaultTokenSeparator, false, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide this sentence into shingles", new string[] { "please divide this", "divide this sentence", "this sentence into", "sentence into shingles" }, new int[] { 0, 7, 14, 19 }, new int[] { 18, 27, 32, 41 }, new int[] { 1, 1, 1, 1 });
        analyzer.Dispose();
    }

    public virtual void TestNoTokenSeparator()
    {
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, "", true, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please", "pleasedivide", "divide", "divideinto", "into", "intoshingles", "shingles" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 6, 13, 13, 18, 18, 27, 27 }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        analyzer.Dispose();
        analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, "", false, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "pleasedivide", "divideinto", "intoshingles" }, new int[] { 0, 7, 14 }, new int[] { 13, 18, 27 }, new int[] { 1, 1, 1 });
        analyzer.Dispose();
    }

    public virtual void TestNullTokenSeparator()
    {
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, null, true, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please", "pleasedivide", "divide", "divideinto", "into", "intoshingles", "shingles" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 6, 13, 13, 18, 18, 27, 27 }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        analyzer.Dispose();
        analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, "", false, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "pleasedivide", "divideinto", "intoshingles" }, new int[] { 0, 7, 14 }, new int[] { 13, 18, 27 }, new int[] { 1, 1, 1 });
        analyzer.Dispose();
    }

    public virtual void TestAltTokenSeparator()
    {
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, "<SEP>", true, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please", "please<SEP>divide", "divide", "divide<SEP>into", "into", "into<SEP>shingles", "shingles" }, new int[] { 0, 0, 7, 7, 14, 14, 19 }, new int[] { 6, 13, 13, 18, 18, 27, 27 }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        analyzer.Dispose();
        analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, "<SEP>", false, false, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please<SEP>divide", "divide<SEP>into", "into<SEP>shingles" }, new int[] { 0, 7, 14 }, new int[] { 13, 18, 27 }, new int[] { 1, 1, 1 });
        analyzer.Dispose();
    }

    public virtual void TestAltFillerToken()
    {
        Analyzer @delegate = new AnonymousAnalyzer();
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(@delegate, ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, ShingleFilter.DefaultTokenSeparator, true, false, "--");
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please", "please divide", "divide", "divide --", "-- shingles", "shingles" }, new int[] { 0, 0, 7, 7, 19, 19 }, new int[] { 6, 13, 13, 19, 27, 27 }, new int[] { 1, 0, 1, 0, 1, 1 });
        analyzer.Dispose();
        @delegate = new AnonymousAnalyzer1();
        analyzer = new ShingleAnalyzerWrapper(@delegate, ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, ShingleFilter.DefaultTokenSeparator, false, false, null);
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please divide", "divide ", " shingles" }, new int[] { 0, 7, 19 }, new int[] { 13, 19, 27 }, new int[] { 1, 1, 1 });
        analyzer.Dispose();
        @delegate = new AnonymousAnalyzer2();
        analyzer = new ShingleAnalyzerWrapper(@delegate, ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, ShingleFilter.DefaultTokenSeparator, false, false, "");
        AssertAnalyzesTo(analyzer, "please divide into shingles", new string[] { "please divide", "divide ", " shingles" }, new int[] { 0, 7, 19 }, new int[] { 13, 19, 27 }, new int[] { 1, 1, 1 });
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            CharArraySet stopSet = StopFilter.MakeStopSet("into");
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            TokenFilter filter = new StopFilter(tokenizer, stopSet);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            CharArraySet stopSet = StopFilter.MakeStopSet("into");
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            TokenFilter filter = new StopFilter(tokenizer, stopSet);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            CharArraySet stopSet = StopFilter.MakeStopSet("into");
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            TokenFilter filter = new StopFilter(tokenizer, stopSet);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    public virtual void TestOutputUnigramsIfNoShinglesSingleToken()
    {
        ShingleAnalyzerWrapper analyzer = new ShingleAnalyzerWrapper(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), ShingleFilter.DefaultMinShingleSize, ShingleFilter.DefaultMaxShingleSize, "", false, true, ShingleFilter.DefaultFillerToken);
        AssertAnalyzesTo(analyzer, "please", new string[] { "please" }, new int[] { 0 }, new int[] { 6 }, new int[] { 1 });
        analyzer.Dispose();
    }
}
