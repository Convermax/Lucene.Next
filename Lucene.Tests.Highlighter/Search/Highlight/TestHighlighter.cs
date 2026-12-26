using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.NGram;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries;
using Lucene.Queries.Function;
using Lucene.Queries.Payloads;
using Lucene.Queries.Spans;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;
using Builder = Lucene.Search.PhraseQuery.Builder;

namespace Lucene.Search.Highlight;

/// <summary>
/// JUnit Test for Highlighter class.
/// </summary>
public class TestHighlighter : BaseTokenStreamTestCase, IFormatter
{
    private IndexReader reader;
    internal static readonly string FieldName = "contents";
    private static readonly string NumericFieldName = "nfield";
    private Query query;
    internal Directory dir1;
    public IndexSearcher Searcher = null;
    internal int numHighlights = 0;
    internal MockAnalyzer analyzer;
    internal TopDocs hits;
    internal FieldType fieldType; // see doc()

    internal readonly FieldType FieldTypeTv = CreateFieldTypeTv();

    private static FieldType CreateFieldTypeTv()
    {
        FieldType fieldType = new FieldType(TextField.TypeStored);
        fieldType.StoreTermVectors = true;
        fieldType.StoreTermVectorPositions = true;
        fieldType.StoreTermVectorPayloads = true;
        fieldType.StoreTermVectorOffsets = true;
        fieldType.Freeze();
        return fieldType;
    }

    internal string[] texts = new string[] { "Hello this is a piece of text that is very long and contains too much preamble and the meat is really here which says kennedy has been shot", "This piece of text refers to Kennedy at the beginning then has a longer piece of text that is very long in the middle and finally ends with another reference to Kennedy", "JFK has been shot", "John Kennedy has been shot", "This text has a typo in referring to Keneddy", "wordx wordy wordz wordx wordy wordx worda wordb wordy wordc", "y z x y z a b", "lets is a the lets is a the lets is a the lets", "Attribute instances are reused for all tokens of a document. Thus, a TokenStream/-Filter needs to update the appropriate Attribute(s) in incrementToken(). The consumer, commonly the Lucene indexer, consumes the data in the Attributes and then calls incrementToken() again until it retuns false, which indicates that the end of the stream was reached. This means that in each call of incrementToken() a TokenStream/-Filter can safely overwrite the data in the Attribute instances. " };

    // Convenience method for succinct tests; doesn't represent "best practice"
    private TokenStream GetAnyTokenStream(string fieldName, int docId)
    {
        return TokenSources.GetTokenStream(fieldName, Searcher.IndexReader.GetTermVectors().Get(docId), Searcher.GetStoredFields().GetDocument(docId).Get(fieldName), analyzer, -1);
    }

    public virtual void TestFunctionScoreQuery()
    {
        TermQuery termQuery = new TermQuery(new Term(FieldName, "very"));
        FunctionScoreQuery query = new FunctionScoreQuery(termQuery, DoubleValuesSource.Constant(1));

        Searcher = NewSearcher(reader);
        TopDocs hits = Searcher.Search(query, 10, new Sort(SortField.FieldDoc, SortField.FieldScore));
        AssertEquals(2, hits.TotalHits.Value);
        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);
        int docId0 = hits.ScoreDocs[0].Doc;
        Document doc = Searcher.GetStoredFields().GetDocument(docId0);
        string storedField = doc.Get(FieldName);

        TokenStream stream = GetAnyTokenStream(FieldName, docId0);
        IFragmenter fragmenter = new SimpleSpanFragmenter(scorer);
        highlighter.TextFragmenter = fragmenter;
        string fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("Hello this is a piece of text that is <B>very</B> long and contains too much preamble and the meat is really here which says kennedy has been shot", fragment);
    }

    public virtual void TestQueryScorerHits()
    {
        PhraseQuery phraseQuery = new PhraseQuery(FieldName, "very", "long");

        query = phraseQuery;
        Searcher = NewSearcher(reader);
        TopDocs hits = Searcher.Search(query, 10);

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);

        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string storedField = doc.Get(FieldName);

            TokenStream stream = GetAnyTokenStream(FieldName, docId);

            IFragmenter fragmenter = new SimpleSpanFragmenter(scorer);

            highlighter.TextFragmenter = fragmenter;

            string fragment = highlighter.GetBestFragment(stream, storedField);

            if (Verbose)
                JavaSystem.Out.Println(fragment);
        }
    }

    public virtual void TestHighlightingCommonTermsQuery()
    {
        CommonTermsQuery query = new CommonTermsQuery(Occur.Must, Occur.Should, 3);
        query.Add(new Term(FieldName, "this")); // stop-word
        query.Add(new Term(FieldName, "long"));
        query.Add(new Term(FieldName, "very"));

        Searcher = NewSearcher(reader);
        TopDocs hits = Searcher.Search(query, 10, new Sort(SortField.FieldDoc, SortField.FieldScore));
        AssertEquals(2, hits.TotalHits.Value);
        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);
        int docId0 = hits.ScoreDocs[0].Doc;
        Document doc = Searcher.GetStoredFields().GetDocument(docId0);
        string storedField = doc.Get(FieldName);

        TokenStream stream = GetAnyTokenStream(FieldName, docId0);
        IFragmenter fragmenter = new SimpleSpanFragmenter(scorer);
        highlighter.TextFragmenter = fragmenter;
        string fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("Hello this is a piece of text that is <B>very</B> <B>long</B> and contains too much preamble and the meat is really here which says kennedy has been shot", fragment);
        int docId1 = hits.ScoreDocs[1].Doc;
        doc = Searcher.GetStoredFields().GetDocument(docId1);
        storedField = doc.Get(FieldName);

        stream = GetAnyTokenStream(FieldName, docId1);
        highlighter.TextFragmenter = new SimpleSpanFragmenter(scorer);
        fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("This piece of text refers to Kennedy at the beginning then has a longer piece of text that is <B>very</B>", fragment);
    }

    public virtual void TestHighlightingSynonymQuery()
    {
        Searcher = NewSearcher(reader);
        Query query = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "jfk")).AddTerm(new Term(FieldName, "kennedy")).Build();
        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);
        TokenStream stream = GetAnyTokenStream(FieldName, 2);
        IFragmenter fragmenter = new SimpleSpanFragmenter(scorer);
        highlighter.TextFragmenter = fragmenter;
        string storedField = Searcher.GetStoredFields().GetDocument(2).Get(FieldName);
        string fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("<B>JFK</B> has been shot", fragment);

        stream = GetAnyTokenStream(FieldName, 3);
        storedField = Searcher.GetStoredFields().GetDocument(3).Get(FieldName);
        fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("John <B>Kennedy</B> has been shot", fragment);
    }

    public virtual void TestHighlightingIndexOrDocValuesQuery()
    {
        Searcher = NewSearcher(reader);
        BooleanQuery.Builder booleanQueryBuilder = new BooleanQuery.Builder();
        booleanQueryBuilder.Add(new TermQuery(new Term(FieldName, "jfk")), Occur.Should);
        booleanQueryBuilder.Add(new TermQuery(new Term(FieldName, "kennedy")), Occur.Should);
        Query indexQuery = booleanQueryBuilder.Build();
        Query dvQuery = TermRangeQuery.NewStringRange(FieldName, "a", "z", true, true);
        Query query = new IndexOrDocValuesQuery(indexQuery, dvQuery);
        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);
        TokenStream stream = GetAnyTokenStream(FieldName, 2);
        string storedField = Searcher.GetStoredFields().GetDocument(2).Get(FieldName);
        string fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("<B>JFK</B> has been shot", fragment);
        stream = GetAnyTokenStream(FieldName, 3);
        storedField = Searcher.GetStoredFields().GetDocument(3).Get(FieldName);
        fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("John <B>Kennedy</B> has been shot", fragment);
    }

    public virtual void TestHighlightUnknownQueryAfterRewrite()
    {
        Query query = new AnonymousQuery();

        Searcher = NewSearcher(reader);
        TopDocs hits = Searcher.Search(query, 10, new Sort(SortField.FieldDoc, SortField.FieldScore));
        AssertEquals(2, hits.TotalHits.Value);
        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);
        int docId0 = hits.ScoreDocs[0].Doc;
        Document doc = Searcher.GetStoredFields().GetDocument(docId0);
        string storedField = doc.Get(FieldName);

        TokenStream stream = GetAnyTokenStream(FieldName, docId0);
        IFragmenter fragmenter = new SimpleSpanFragmenter(scorer);
        highlighter.TextFragmenter = fragmenter;
        string fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("Hello this is a piece of text that is <B>very</B> <B>long</B> and contains too much preamble and the meat is really here which says kennedy has been shot", fragment);
        int docId1 = hits.ScoreDocs[1].Doc;
        doc = Searcher.GetStoredFields().GetDocument(docId1);
        storedField = doc.Get(FieldName);

        stream = GetAnyTokenStream(FieldName, docId1);
        highlighter.TextFragmenter = new SimpleSpanFragmenter(scorer);
        fragment = highlighter.GetBestFragment(stream, storedField);
        AssertEquals("This piece of text refers to Kennedy at the beginning then has a longer piece of text that is <B>very</B>", fragment);
    }

    private sealed class AnonymousQuery() : Query
    {
        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            CommonTermsQuery query = new CommonTermsQuery(Occur.Must, Occur.Should, 3);
            query.Add(new Term(FieldName, "this")); // stop-word
            query.Add(new Term(FieldName, "long"));
            query.Add(new Term(FieldName, "very"));
            return query;
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return null;
        }

        public override int GetHashCode()
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        }

        public override bool Equals(Query obj)
        {
            return obj == this;
        }
    }

    public virtual void TestHighlightingWithDefaultField()
    {
        string s1 = "I call our world Flatland, not because we call it so,";

        // Verify that a query against the default field results in text being
        // highlighted
        // regardless of the field name.
        PhraseQuery q = new PhraseQuery(3, FieldName, "world", "flatland");

        string expected = "I call our <B>world</B> <B>Flatland</B>, not because we call it so,";
        string observed = HighlightField(q, "SOME_FIELD_NAME", s1);
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Query in the default field results in text for *ANY* field being highlighted", expected, observed);

        // Verify that a query against a named field does not result in any
        // highlighting
        // when the query field name differs from the name of the field being
        // highlighted,
        // which in this example happens to be the default field name.
        q = new PhraseQuery(3, "text", "world", "flatland");

        expected = s1;
        observed = HighlightField(q, FieldName, s1);
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Query in a named field does not result in highlighting when that field isn't in the query", s1, HighlightField(q, FieldName, s1));
    }

    /// <summary>
    /// This method intended for use with <c>testHighlightingWithDefaultField()</c>
    /// </summary>
    private string HighlightField(Query query, string fieldName, string text)
    {
        TokenStream tokenStream = analyzer.GetTokenStream(fieldName, text);
        // Assuming "<B>", "</B>" used to highlight
        SimpleHTMLFormatter formatter = new SimpleHTMLFormatter();
        QueryScorer scorer = new QueryScorer(query, fieldName, FieldName);
        Highlighter highlighter = new Highlighter(formatter, scorer);
        highlighter.TextFragmenter = new SimpleFragmenter(int.MaxValue);

        string rv = highlighter.GetBestFragments(tokenStream, text, 1, "(FIELD TEXT TRUNCATED)");
        return rv.Length == 0 ? text : rv;
    }

    public virtual void TestSimpleSpanHighlighter()
    {
        DoSearching(new TermQuery(new Term(FieldName, "kennedy")));

        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            string text = Searcher.GetStoredFields().GetDocument(hits.ScoreDocs[i].Doc).Get(FieldName);
            TokenStream tokenStream = analyzer.GetTokenStream(FieldName, text);
            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        // Not sure we can assert anything here - just running to check we dont
        // throw any exceptions
    }

    // LUCENE-2229
    public virtual void TestSimpleSpanHighlighterWithStopWordsStraddlingFragmentBoundaries()
    {
        DoSearching(new PhraseQuery(FieldName, "all", "tokens"));

        int maxNumFragmentsRequired = 1;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(scorer);

        AssertEquals("Must have one hit", 1, hits.TotalHits.Value);
        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            string text = Searcher.GetStoredFields().GetDocument(hits.ScoreDocs[i].Doc).Get(FieldName);
            TokenStream tokenStream = analyzer.GetTokenStream(FieldName, text);

            highlighter.TextFragmenter = new SimpleSpanFragmenter(scorer, 36);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);

            AssertTrue("Fragment must be less than 60 characters long", result.Length < 60);
        }
    }

    // LUCENE-1752
    public virtual void TestRepeatingTermsInMultBooleans()
    {
        string content = "x y z a b c d e f g b c g";
        string f1 = "f1";
        string f2 = "f2";

        PhraseQuery f1ph1 = new PhraseQuery(f1, "a", "b", "c", "d");

        PhraseQuery f2ph1 = new PhraseQuery(f2, "a", "b", "c", "d");

        PhraseQuery f1ph2 = new PhraseQuery(f1, "b", "c", "g");

        PhraseQuery f2ph2 = new PhraseQuery(f2, "b", "c", "g");

        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        BooleanQuery.Builder leftChild = new BooleanQuery.Builder();
        leftChild.Add(f1ph1, Occur.Should);
        leftChild.Add(f2ph1, Occur.Should);
        booleanQuery.Add(leftChild.Build(), Occur.Must);

        BooleanQuery.Builder rightChild = new BooleanQuery.Builder();
        rightChild.Add(f1ph2, Occur.Should);
        rightChild.Add(f2ph2, Occur.Should);
        booleanQuery.Add(rightChild.Build(), Occur.Must);

        QueryScorer scorer = new QueryScorer(booleanQuery.Build(), f1);
        scorer.IsExpandMultiTermQuery = false;

        Highlighter h = new Highlighter(this, scorer);

        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);

        h.GetBestFragment(analyzer, f1, content);

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 7);
    }

    public virtual void TestSimpleQueryScorerPhraseHighlighting()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term(FieldName, "very"), 0);
        builder.Add(new Term(FieldName, "long"), 1);
        builder.Add(new Term(FieldName, "contains"), 3);
        PhraseQuery phraseQuery = builder.Build();
        DoSearching(phraseQuery);

        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 3);

        numHighlights = 0;

        builder = new PhraseQuery.Builder();
        builder.Add(new Term(FieldName, "piece"), 1);
        builder.Add(new Term(FieldName, "text"), 3);
        builder.Add(new Term(FieldName, "refers"), 4);
        builder.Add(new Term(FieldName, "kennedy"), 6);
        phraseQuery = builder.Build();

        DoSearching(phraseQuery);

        maxNumFragmentsRequired = 2;

        scorer = new QueryScorer(query, FieldName);
        highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 4);

        numHighlights = 0;

        builder = new PhraseQuery.Builder();
        builder.Add(new Term(FieldName, "lets"), 0);
        builder.Add(new Term(FieldName, "lets"), 4);
        builder.Add(new Term(FieldName, "lets"), 8);
        builder.Add(new Term(FieldName, "lets"), 12);
        phraseQuery = builder.Build();

        DoSearching(phraseQuery);

        maxNumFragmentsRequired = 2;

        scorer = new QueryScorer(query, FieldName);
        highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 4);
    }

    public virtual void TestSpanRegexQuery()
    {
        query = new SpanOrQuery(new SpanMultiTermQueryWrapper<RegexpQuery>(new RegexpQuery(new Term(FieldName, "ken.*"))));
        Searcher = NewSearcher(reader);
        hits = Searcher.Search(query, 100);
        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 5);
    }

    public virtual void TestRegexQuery()
    {
        query = new RegexpQuery(new Term(FieldName, "ken.*"));
        Searcher = NewSearcher(reader);
        hits = Searcher.Search(query, 100);
        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 5);
    }

    public virtual void TestExternalReader()
    {
        query = new RegexpQuery(new Term(FieldName, "ken.*"));
        Searcher = NewSearcher(reader);
        hits = Searcher.Search(query, 100);
        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, reader, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue(reader.GetDocFreq(new Term(FieldName, "hello")) > 0);
        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 5);
    }

    public virtual void TestDimensionalRangeQuery()
    {
        // doesn't currently highlight, but make sure it doesn't cause exception either
        query = IntPoint.NewRangeQuery(NumericFieldName, 2, 6);
        Searcher = NewSearcher(reader);
        hits = Searcher.Search(query, 100);
        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            string text = Searcher.GetStoredFields().GetDocument(hits.ScoreDocs[i].Doc).GetField(NumericFieldName).NumericValue.ToString();
            TokenStream tokenStream = analyzer.GetTokenStream(FieldName, text);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            //      String result =
            highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            // if (VERBOSE) System.out.println("\t" + result);
        }
    }

    public virtual void TestSimpleQueryScorerPhraseHighlighting2()
    {
        PhraseQuery phraseQuery = new PhraseQuery(5, FieldName, "text", "piece", "long");
        DoSearching(phraseQuery);

        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);
        highlighter.TextFragmenter = new SimpleFragmenter(40);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 6);
    }

    public virtual void TestSimpleQueryScorerPhraseHighlighting3()
    {
        PhraseQuery phraseQuery = new PhraseQuery(FieldName, "x", "y", "z");
        DoSearching(phraseQuery);

        int maxNumFragmentsRequired = 2;

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);
            QueryScorer scorer = new QueryScorer(query, FieldName);
            Highlighter highlighter = new Highlighter(this, scorer);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);

            AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 3);
        }
    }

    public virtual void TestSimpleSpanFragmenter()
    {
        Builder builder = new PhraseQuery.Builder();
        builder.Add(new Term(FieldName, "piece"), 0);
        builder.Add(new Term(FieldName, "text"), 2);
        builder.Add(new Term(FieldName, "very"), 5);
        builder.Add(new Term(FieldName, "long"), 6);
        PhraseQuery phraseQuery = builder.Build();
        DoSearching(phraseQuery);

        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleSpanFragmenter(scorer, 5);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        phraseQuery = new PhraseQuery(FieldName, "been", "shot");

        DoSearching(query);

        maxNumFragmentsRequired = 2;

        scorer = new QueryScorer(query, FieldName);
        highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            string text = Searcher.GetStoredFields().GetDocument(hits.ScoreDocs[i].Doc).Get(FieldName);
            TokenStream tokenStream = analyzer.GetTokenStream(FieldName, text);

            highlighter.TextFragmenter = new SimpleSpanFragmenter(scorer, 20);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }
    }

    // position sensitive query added after position insensitive query
    public virtual void TestPosTermStdTerm()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "y")), Occur.Should);

        PhraseQuery phraseQuery = new PhraseQuery(FieldName, "x", "y", "z");
        booleanQuery.Add(phraseQuery, Occur.Should);

        DoSearching(booleanQuery.Build());

        int maxNumFragmentsRequired = 2;

        QueryScorer scorer = new QueryScorer(query, FieldName);
        Highlighter highlighter = new Highlighter(this, scorer);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);

            AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 4);
        }
    }

    public virtual void TestQueryScorerMultiPhraseQueryHighlighting()
    {
        MultiPhraseQuery.Builder mpqb = new MultiPhraseQuery.Builder();

        mpqb.Add(new Term[] { new Term(FieldName, "wordx"), new Term(FieldName, "wordb") });
        mpqb.Add(new Term(FieldName, "wordy"));

        DoSearching(mpqb.Build());
        int maxNumFragmentsRequired = 2;
        AssertExpectedHighlightCount(maxNumFragmentsRequired, 6);
    }

    public virtual void TestQueryScorerMultiPhraseQueryHighlightingWithGap()
    {
        MultiPhraseQuery.Builder mpqb = new MultiPhraseQuery.Builder();

        /*
        * The toString of MultiPhraseQuery doesn't work so well with these
        * out-of-order additions, but the Query itself seems to match accurately.
        */

        mpqb.Add(new Term[] { new Term(FieldName, "wordz") }, 2);
        mpqb.Add(new Term[] { new Term(FieldName, "wordx") }, 0);

        DoSearching(mpqb.Build());
        int maxNumFragmentsRequired = 1;
        int expectedHighlights = 2;

        AssertExpectedHighlightCount(maxNumFragmentsRequired, expectedHighlights);
    }

    public virtual void TestNearSpanSimpleQuery()
    {
        DoSearching(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FieldName, "beginning")), new SpanTermQuery(new Term(FieldName, "kennedy")) }, 3, false));

        TestHighlightRunner helper = new AnonymousTestHighlightRunner(this);

        helper.Run();

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 2);
    }

    private sealed class AnonymousTestHighlightRunner(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            mode = query;
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
        }
    }

    public virtual void TestSimpleQueryTermScorerHighlighter()
    {
        DoSearching(new TermQuery(new Term(FieldName, "kennedy")));
        Highlighter highlighter = new Highlighter(new QueryTermScorer(query));
        highlighter.TextFragmenter = new SimpleFragmenter(40);
        int maxNumFragmentsRequired = 2;
        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }
        // Not sure we can assert anything here - just running to check we dont
        // throw any exceptions
    }

    public virtual void TestSpanHighlighting()
    {
        Query query1 = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FieldName, "wordx")), new SpanTermQuery(new Term(FieldName, "wordy")) }, 1, false);
        Query query2 = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FieldName, "wordy")), new SpanTermQuery(new Term(FieldName, "wordc")) }, 1, false);
        BooleanQuery.Builder bquery = new BooleanQuery.Builder();
        bquery.Add(query1, Occur.Should);
        bquery.Add(query2, Occur.Should);
        DoSearching(bquery.Build());
        TestHighlightRunner helper = new AnonymousTestHighlightRunner1(this);

        helper.Run();
        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 7);
    }

    private sealed class AnonymousTestHighlightRunner1(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            mode = query;
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
        }
    }

    public virtual void TestNotSpanSimpleQuery()
    {
        DoSearching(new SpanNotQuery(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FieldName, "shot")), new SpanTermQuery(new Term(FieldName, "kennedy")) }, 3, false), new SpanTermQuery(new Term(FieldName, "john"))));
        TestHighlightRunner helper = new AnonymousTestHighlightRunner2(this);

        helper.Run();
        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 4);
    }

    private sealed class AnonymousTestHighlightRunner2(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            mode = query;
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
        }
    }

    public virtual void TestGetBestFragmentsSimpleQuery()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner3(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner3(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            pclass.DoSearching(new TermQuery(new Term(FieldName, "kennedy")));
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);
        }
    }

    public virtual void TestGetBestFragmentsConstantScore()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner4(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner4(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            if (Random().NextBoolean())
            {
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                bq.Add(new ConstantScoreQuery(new TermQuery(new Term(FieldName, "kennedy"))), Occur.Must);
                bq.Add(new ConstantScoreQuery(new TermQuery(new Term(FieldName, "kennedy"))), Occur.Must);
                pclass.DoSearching(bq.Build());
            }
            else
            {
                pclass.DoSearching(new ConstantScoreQuery(new TermQuery(new Term(FieldName, "kennedy"))));
            }

            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);
        }
    }

    public virtual void TestGetFuzzyFragments()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner5(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner5(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            FuzzyQuery fuzzyQuery = new FuzzyQuery(new Term(FieldName, "kinnedy"), 2, FuzzyQuery.DefaultPrefixLength, FuzzyQuery.DefaultMaxExpansions, FuzzyQuery.DefaultTranspositions, MultiTermQuery.ScoringBooleanRewrite);
            pclass.DoSearching(fuzzyQuery);
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass, true);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);
        }
    }

    public virtual void TestGetWildCardFragments()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner6(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner6(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            WildcardQuery wildcardQuery = new WildcardQuery(new Term(FieldName, "k?nnedy"), MultiTermQuery.ScoringBooleanRewrite);
            pclass.DoSearching(wildcardQuery);
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);
        }
    }

    public virtual void TestGetMidWildCardFragments()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner7(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner7(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            WildcardQuery wildcardQuery = new WildcardQuery(new Term(FieldName, "k*dy"), MultiTermQuery.ScoringBooleanRewrite);
            pclass.DoSearching(wildcardQuery);
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 5);
        }
    }

    public virtual void TestGetRangeFragments()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner8(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner8(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;

            // Need to explicitly set the QueryParser property to use TermRangeQuery
            // rather
            // than RangeFilters
            pclass.query = new TermRangeQuery(FieldName, new BytesRef("kannedy"), new BytesRef("kznnedy"), true, true, MultiTermQuery.ScoringBooleanRewrite);
            pclass.DoSearching(pclass.query);

            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 5);
        }
    }

    public virtual void TestConstantScoreMultiTermQuery()
    {
        numHighlights = 0;

        query = new WildcardQuery(new Term(FieldName, "ken*"), MultiTermQuery.ConstantScoreBlendedRewrite);
        Searcher = NewSearcher(reader);
        // can't rewrite ConstantScore if you want to highlight it -
        // it rewrites to ConstantScoreQuery which cannot be highlighted
        // query = unReWrittenQuery.rewrite(reader);
        if (Verbose)
            JavaSystem.Out.Println("Searching for: " + query.ToString(FieldName));
        hits = Searcher.Search(query, 1000);

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);
            int maxNumFragmentsRequired = 2;
            string fragmentSeparator = "...";
            QueryScorer scorer = new QueryScorer(query, TestHighlighter.FieldName);

            Highlighter highlighter = new Highlighter(this, scorer);

            highlighter.TextFragmenter = new SimpleFragmenter(20);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, fragmentSeparator);
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 5);

        // try null field
        hits = Searcher.Search(query, 1000);

        numHighlights = 0;

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);
            int maxNumFragmentsRequired = 2;
            string fragmentSeparator = "...";
            QueryScorer scorer = new QueryScorer(query, null);

            Highlighter highlighter = new Highlighter(this, scorer);

            highlighter.TextFragmenter = new SimpleFragmenter(20);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, fragmentSeparator);
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 5);

        // try default field
        hits = Searcher.Search(query, 1000);

        numHighlights = 0;

        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = Searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(FieldName);
            TokenStream tokenStream = GetAnyTokenStream(FieldName, docId);
            int maxNumFragmentsRequired = 2;
            string fragmentSeparator = "...";
            QueryScorer scorer = new QueryScorer(query, "random_field", TestHighlighter.FieldName);

            Highlighter highlighter = new Highlighter(this, scorer);

            highlighter.TextFragmenter = new SimpleFragmenter(20);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, fragmentSeparator);
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);
        }

        AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == 5);
    }

    public virtual void TestGetBestFragmentsPhrase()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner9(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner9(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            PhraseQuery phraseQuery = new PhraseQuery(FieldName, "john", "kennedy");
            pclass.DoSearching(phraseQuery);
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            // Currently highlights "John" and "Kennedy" separately
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 2);
        }
    }

    public virtual void TestGetBestFragmentsQueryScorer()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner10(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner10(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            SpanQuery[] clauses = new SpanQuery[] { new SpanTermQuery(new Term("contents", "john")), new SpanTermQuery(new Term("contents", "kennedy")) };

            SpanNearQuery snq = new SpanNearQuery(clauses, 1, true);
            pclass.DoSearching(snq);
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            // Currently highlights "John" and "Kennedy" separately
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 2);
        }
    }

    public virtual void TestOffByOne()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner11(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner11(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            TermQuery query = new TermQuery(new Term("data", "help"));
            Highlighter hg = new Highlighter(new SimpleHTMLFormatter(), new QueryTermScorer(query));
            hg.TextFragmenter = new NullFragmenter();

            string match = hg.GetBestFragment(pclass.analyzer, "data", "help me [54-65]");
            AssertEquals("<B>help</B> me [54-65]", match);
        }
    }

    public virtual void TestGetBestFragmentsFilteredQuery()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner12(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner12(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            SpanQuery[] clauses = new SpanQuery[] { new SpanTermQuery(new Term("contents", "john")), new SpanTermQuery(new Term("contents", "kennedy")) };
            SpanNearQuery snq = new SpanNearQuery(clauses, 1, true);
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(snq, Occur.Must);
            bq.Add(TermRangeQuery.NewStringRange("contents", "john", "john", true, true), Occur.Filter);

            pclass.DoSearching(bq.Build());
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            // Currently highlights "John" and "Kennedy" separately
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 2);
        }
    }

    public virtual void TestGetBestFragmentsFilteredPhraseQuery()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner13(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner13(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            PhraseQuery pq = new PhraseQuery("contents", "john", "kennedy");
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(pq, Occur.Must);
            bq.Add(TermRangeQuery.NewStringRange("contents", "john", "john", true, true), Occur.Filter);

            pclass.DoSearching(bq.Build());
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            // Currently highlights "John" and "Kennedy" separately
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 2);
        }
    }

    public virtual void TestGetBestFragmentsMultiTerm()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner14(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner14(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
            booleanQuery.Add(new TermQuery(new Term(FieldName, "john")), Occur.Should);
            PrefixQuery prefixQuery = new PrefixQuery(new Term(FieldName, "kenn"), MultiTermQuery.ScoringBooleanRewrite);
            booleanQuery.Add(prefixQuery, Occur.Should);

            pclass.DoSearching(booleanQuery.Build());
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, pclass.query, pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 5);
        }
    }

    public virtual void TestGetBestFragmentsWithOr()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner15(this);
        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner15(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;

            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term(FieldName, "jfk")), Occur.Should);
            query.Add(new TermQuery(new Term(FieldName, "kennedy")), Occur.Should);

            pclass.DoSearching(query.Build());
            DoStandardHighlights(pclass.analyzer, pclass.Searcher, pclass.hits, query.Build(), pclass);
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 5);
        }
    }

    public virtual void TestGetBestSingleFragment()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner16(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner16(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.DoSearching(new TermQuery(new Term(FieldName, "kennedy")));
            pclass.numHighlights = 0;
            for (int i = 0; i < pclass.hits.TotalHits.Value; i++)
            {
                int docId = pclass.hits.ScoreDocs[i].Doc;
                Document doc = pclass.Searcher.GetStoredFields().GetDocument(docId);
                string text = doc.Get(FieldName);
                TokenStream tokenStream = pclass.GetAnyTokenStream(FieldName, docId);

                Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass);
                highlighter.TextFragmenter = new SimpleFragmenter(40);
                string result = highlighter.GetBestFragment(tokenStream, text);
                if (Verbose)
                    JavaSystem.Out.Println("\t" + result);
            }

            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);

            pclass.numHighlights = 0;
            for (int i = 0; i < pclass.hits.TotalHits.Value; i++)
            {
                int docId = pclass.hits.ScoreDocs[i].Doc;
                Document doc = pclass.Searcher.GetStoredFields().GetDocument(docId);
                string text = doc.Get(FieldName);
                TokenStream tokenStream = pclass.GetAnyTokenStream(FieldName, docId);
                Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass);
                highlighter.GetBestFragment(tokenStream, text);
            }

            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);

            pclass.numHighlights = 0;
            for (int i = 0; i < pclass.hits.TotalHits.Value; i++)
            {
                int docId = pclass.hits.ScoreDocs[i].Doc;
                Document doc = pclass.Searcher.GetStoredFields().GetDocument(docId);
                string text = doc.Get(FieldName);
                TokenStream tokenStream = pclass.GetAnyTokenStream(FieldName, docId);

                Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass);
                highlighter.GetBestFragments(tokenStream, text, 10);
            }

            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);
        }
    }

    public virtual void TestNotRewriteMultiTermQuery()
    {
        // field "bar": (not the field we ultimately want to extract)
        MultiTermQuery mtq = new TermRangeQuery("bar", new BytesRef("aa"), new BytesRef("zz"), true, true);
        WeightedSpanTermExtractor extractor = new AnonymousWeightedSpanTermExtractor(mtq);
        extractor.ExpandMultiTermQuery = true;
        extractor.SetMaxDocCharsToAnalyze(51200);
        extractor.GetWeightedSpanTerms(mtq, 3, new CannedTokenStream(new Token("aa", 0, 2), new Token("bb", 2, 4)), "foo"); // field "foo"
    }

    private sealed class AnonymousWeightedSpanTermExtractor(MultiTermQuery mtq) : WeightedSpanTermExtractor
    {
        protected override void Extract(Query query, float boost, IDictionary<string, WeightedSpanTerm> terms)
        {
            AssertEquals(mtq, query);
            base.Extract(query, boost, terms);
        }
    }

    public virtual void TestFieldExistsQuery()
    {
        Query q = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "term")), Occur.Must).Add(new FieldExistsQuery("field"), Occur.Must).Build();

        WeightedSpanTermExtractor extractor = new WeightedSpanTermExtractor();
        extractor.GetWeightedSpanTerms(q, 1, new CannedTokenStream(new Token("term", 0, 4)), "field");
    }

    public virtual void TestGetBestSingleFragmentWithWeights()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner17(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner17(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            WeightedSpanTerm[] wTerms = new WeightedSpanTerm[2];
            wTerms[0] = new WeightedSpanTerm(10F, "hello");

            IList<PositionSpan> positionSpans = new List<PositionSpan>();
            positionSpans.Add(new PositionSpan(0, 0));
            wTerms[0].AddPositionSpans(positionSpans);

            wTerms[1] = new WeightedSpanTerm(1F, "kennedy");
            positionSpans = new List<PositionSpan>();
            positionSpans.Add(new PositionSpan(14, 14));
            wTerms[1].AddPositionSpans(positionSpans);

            Highlighter highlighter = GetHighlighter(wTerms, pclass); // new
            // Highlighter(new
            // QueryTermScorer(wTerms));
            TokenStream tokenStream = pclass.analyzer.GetTokenStream(FieldName, pclass.texts[0]);
            highlighter.TextFragmenter = new SimpleFragmenter(2);

            string result = highlighter.GetBestFragment(tokenStream, pclass.texts[0]).Trim();
            AssertTrue("Failed to find best section using weighted terms. Found: [" + result + "]", "<B>Hello</B>".Equals(result));

            // readjust weights
            wTerms[1].Weight = 50F;
            tokenStream = pclass.analyzer.GetTokenStream(FieldName, pclass.texts[0]);
            highlighter = GetHighlighter(wTerms, pclass);
            highlighter.TextFragmenter = new SimpleFragmenter(2);

            result = highlighter.GetBestFragment(tokenStream, pclass.texts[0]).Trim();
            AssertTrue("Failed to find best section using weighted terms. Found: " + result, "<B>kennedy</B>".Equals(result));
        }
    }

    // tests a "complex" analyzer that produces multiple
    // overlapping tokens
    public virtual void TestOverlapAnalyzer()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner18(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner18(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            Dictionary<string, string> synonyms = new Dictionary<string, string>();
            synonyms.Put("football", "soccer,footie");
            using (Analyzer analyzer = new SynonymAnalyzer(synonyms))
            {
                string s = "football-soccer in the euro 2004 footie competition";

                BooleanQuery.Builder query = new BooleanQuery.Builder();
                query.Add(new TermQuery(new Term("bookid", "football")), Occur.Should);
                query.Add(new TermQuery(new Term("bookid", "soccer")), Occur.Should);
                query.Add(new TermQuery(new Term("bookid", "footie")), Occur.Should);

                Highlighter highlighter = GetHighlighter(query.Build(), null, pclass);

                // Get 3 best fragments and separate with a "..."
                TokenStream tokenStream = analyzer.GetTokenStream(null, s);

                string result = highlighter.GetBestFragments(tokenStream, s, 3, "...");
                string expectedResult = "<B>football</B>-<B>soccer</B> in the euro 2004 <B>footie</B> competition";
                AssertTrue("overlapping analyzer should handle highlights OK, expected:" + expectedResult + " actual:" + result, expectedResult.Equals(result));
            }
        }
    }

    public virtual void TestGetSimpleHighlight()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner19(this);
        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner19(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            pclass.DoSearching(new TermQuery(new Term(FieldName, "kennedy")));
            // new Highlighter(TestHighlighter.this, new QueryTermScorer(query));
            for (int i = 0; i < pclass.hits.TotalHits.Value; i++)
            {
                string text = pclass.Searcher.GetStoredFields().GetDocument(pclass.hits.ScoreDocs[i].Doc).Get(FieldName);
                TokenStream tokenStream = pclass.analyzer.GetTokenStream(FieldName, text);
                Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass);
                string result = highlighter.GetBestFragment(tokenStream, text);
                if (Verbose)
                    JavaSystem.Out.Println("\t" + result);
            }

            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 4);
        }
    }

    public virtual void TestGetTextFragments()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner20(this);
        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner20(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.DoSearching(new TermQuery(new Term(FieldName, "kennedy")));

            for (int i = 0; i < pclass.hits.TotalHits.Value; i++)
            {
                int docId = pclass.hits.ScoreDocs[i].Doc;
                Document doc = pclass.Searcher.GetStoredFields().GetDocument(docId);
                string text = doc.Get(FieldName);
                TokenStream tokenStream = pclass.GetAnyTokenStream(FieldName, docId);

                Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass); // new Highlighter(this, new
                // QueryTermScorer(query));
                highlighter.TextFragmenter = new SimpleFragmenter(20);
                string[] stringResults = highlighter.GetBestFragments(tokenStream, text, 10);

                tokenStream = pclass.analyzer.GetTokenStream(FieldName, text);
                TextFragment[] fragmentResults = highlighter.GetBestTextFragments(tokenStream, text, true, 10);

                AssertTrue("Failed to find correct number of text Fragments: " + fragmentResults.Length + " vs " + stringResults.Length, fragmentResults.Length == stringResults.Length);
                for (int j = 0; j < stringResults.Length; j++)
                {
                    if (Verbose)
                        JavaSystem.Out.Println(fragmentResults[j]);
                    AssertTrue("Failed to find same text Fragments: " + fragmentResults[j] + " found", fragmentResults[j].ToString().Equals(stringResults[j]));
                }
            }
        }
    }

    public virtual void TestMaxSizeHighlight()
    {
        // we disable MockTokenizer checks because we will forcefully limit the
        // tokenstream and call end() before incrementToken() returns false.
        // But we first need to clear the re-used tokenstream components that have enableChecks.
        analyzer.ReuseStrategy.SetReusableComponents(analyzer, FieldName, null);
        analyzer.SetEnableChecks(false);
        TestHighlightRunner helper = new AnonymousTestHighlightRunner21(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner21(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            pclass.DoSearching(new TermQuery(new Term(FieldName, "meat")));
            TokenStream tokenStream = pclass.analyzer.GetTokenStream(FieldName, pclass.texts[0]);
            Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass); // new Highlighter(this, new
            // QueryTermScorer(query));
            highlighter.MaxDocCharsToAnalyze = 30;

            highlighter.GetBestFragment(tokenStream, pclass.texts[0]);
            AssertTrue("Setting MaxDocBytesToAnalyze should have prevented " + "us from finding matches for this record: " + pclass.numHighlights + " found", pclass.numHighlights == 0);
        }
    }

    public virtual void TestMaxSizeHighlightTruncates()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner22();

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner22() : TestHighlightRunner
    {
        public override void Run()
        {
            string goodWord = "goodtoken";
            CharacterRunAutomaton stopWords = new CharacterRunAutomaton(Automata.MakeString("stoppedtoken"));
            // we disable MockTokenizer checks because we will forcefully limit the
            // tokenstream and call end() before incrementToken() returns false.
            MockAnalyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true, stopWords);
            analyzer.SetEnableChecks(false);
            TermQuery query = new TermQuery(new Term("data", goodWord));

            string match;
            StringBuilder sb = new StringBuilder();
            sb.Append(goodWord);
            for (int i = 0; i < 10000; i++)
            {
                sb.Append(" ");
                // only one stopword
                sb.Append("stoppedtoken");
            }

            SimpleHTMLFormatter fm = new SimpleHTMLFormatter();
            Highlighter hg = GetHighlighter(query, "data", fm); // new Highlighter(fm,
            // new
            // QueryTermScorer(query));
            hg.TextFragmenter = new NullFragmenter();
            hg.MaxDocCharsToAnalyze = 100;
            match = hg.GetBestFragment(analyzer, "data", sb.ToString());
            AssertTrue("Matched text should be no more than 100 chars in length ", match.Length < hg.MaxDocCharsToAnalyze);

            // add another tokenized word to the overrall length - but set way
            // beyond
            // the length of text under consideration (after a large slug of stop
            // words
            // + whitespace)
            sb.Append(" ");
            sb.Append(goodWord);
            match = hg.GetBestFragment(analyzer, "data", sb.ToString());
            AssertTrue("Matched text should be no more than 100 chars in length ", match.Length < hg.MaxDocCharsToAnalyze);
        }
    }

    public virtual void TestMaxSizeEndHighlight()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner23();
        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner23() : TestHighlightRunner
    {
        public override void Run()
        {
            CharacterRunAutomaton stopWords = new CharacterRunAutomaton(new RegExp("i[nt]").ToAutomaton());
            TermQuery query = new TermQuery(new Term("text", "searchterm"));

            string text = "this is a text with searchterm in it";
            SimpleHTMLFormatter fm = new SimpleHTMLFormatter();
            Highlighter hg = GetHighlighter(query, "text", fm);
            hg.TextFragmenter = new NullFragmenter();
            hg.MaxDocCharsToAnalyze = 36;
            string match = hg.GetBestFragment(new MockAnalyzer(Random(), MockTokenizer.Simple, true, stopWords), "text", text);
            AssertTrue("Matched text should contain remainder of text after highlighted query ", match.EndsWith("in it"));
        }
    }

    public virtual void TestHighlighterWithPhraseQuery()
    {
        string fieldName = "substring";
        PhraseQuery query = new PhraseQuery(fieldName, new BytesRef[] { new BytesRef("uchu") });

        AssertHighlighting(query, new SimpleHTMLFormatter("<b>", "</b>"), "Buchung", "B<b>uchu</b>ng", fieldName);
    }

    public virtual void TestHighlighterWithMultiPhraseQuery()
    {
        string fieldName = "substring";
        MultiPhraseQuery mpq = new MultiPhraseQuery.Builder().Add(new Term(fieldName, "uchu")).Build();

        AssertHighlighting(mpq, new SimpleHTMLFormatter("<b>", "</b>"), "Buchung", "B<b>uchu</b>ng", fieldName);
    }

    private void AssertHighlighting(Query query, IFormatter formatter, string text, string expected, string fieldName)
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        QueryScorer fragmentScorer = new QueryScorer(query, fieldName);
        Highlighter highlighter = new Highlighter(formatter, fragmentScorer);
        highlighter.TextFragmenter = new SimpleFragmenter(100);
        string fragment = highlighter.GetBestFragment(analyzer, fieldName, text);

        AssertEquals(expected, fragment);
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new NGramTokenizer(4, 4));
        }
    }

    public virtual void TestUnRewrittenQuery()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner24(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner24(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.numHighlights = 0;
            // test to show how rewritten query can still be used
            pclass.Searcher = NewSearcher(pclass.reader);

            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new WildcardQuery(new Term(FieldName, "jf?")), Occur.Should);
            query.Add(new WildcardQuery(new Term(FieldName, "kenned*")), Occur.Should);

            if (Verbose)
                JavaSystem.Out.Println("Searching with primitive query");
            // forget to set this and...
            // query=query.rewrite(reader);
            TopDocs hits = pclass.Searcher.Search(query.Build(), 1000);

            // create an instance of the highlighter with the tags used to surround
            // highlighted text
            // QueryHighlightExtractor highlighter = new
            // QueryHighlightExtractor(this,
            // query, new StandardAnalyzer(TEST_VERSION));
            int maxNumFragmentsRequired = 3;

            for (int i = 0; i < hits.TotalHits.Value; i++)
            {
                int docId = hits.ScoreDocs[i].Doc;
                Document doc = pclass.Searcher.GetStoredFields().GetDocument(docId);
                string text = doc.Get(FieldName);
                TokenStream tokenStream = pclass.GetAnyTokenStream(FieldName, docId);
                Highlighter highlighter = GetHighlighter(query.Build(), FieldName, pclass, false);

                highlighter.TextFragmenter = new SimpleFragmenter(40);

                string highlightedText = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");

                if (Verbose)
                    JavaSystem.Out.Println(highlightedText);
            }
            // We expect to have zero highlights if the query is multi-terms and is
            // not
            // rewritten!
            AssertTrue("Failed to find correct number of highlights " + pclass.numHighlights + " found", pclass.numHighlights == 0);
        }
    }

    public virtual void TestNoFragments()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner25(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner25(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            pclass.DoSearching(new TermQuery(new Term(FieldName, "aninvalidquerywhichshouldyieldnoresults")));

            foreach (string text in pclass.texts)
            {
                TokenStream tokenStream = pclass.analyzer.GetTokenStream(FieldName, text);
                Highlighter highlighter = GetHighlighter(pclass.query, FieldName, pclass);
                string result = highlighter.GetBestFragment(tokenStream, text);
                AssertNull("The highlight result should be null for text with no query terms", result);
            }
        }
    }

    /// <summary>
    /// Demonstrates creation of an XHTML compliant doc using new encoding facilities.
    /// </summary>
    public virtual void TestEncoding()
    {
        string rawDocContent = "\"Smith & sons' prices < 3 and >4\" claims article";
        // run the highlighter on the raw content (scorer does not score any tokens
        // for
        // highlighting but scores a single fragment for selection
        Highlighter highlighter = new Highlighter(this, new SimpleHTMLEncoder(), new AnonymousScorer());
        highlighter.TextFragmenter = new SimpleFragmenter(2000);
        TokenStream tokenStream = analyzer.GetTokenStream(FieldName, rawDocContent);

        string encodedSnippet = highlighter.GetBestFragments(tokenStream, rawDocContent, 1, "");
        // An ugly bit of XML creation:
        string xhtml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + "<html xmlns=\"http://www.w3.org/1999/xhtml\" xml:lang=\"en\" lang=\"en\">\n" + "<head>\n" + "<title>My Test HTML Document</title>\n" + "</head>\n" + "<body>\n" + "<h2>" + encodedSnippet + "</h2>\n" + "</body>\n" + "</html>";
        // now an ugly built of XML parsing to test the snippet is encoded OK
        System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
        doc.LoadXml(xhtml);
        System.Xml.XmlNodeList nodes = doc.GetElementsByTagName("body");
        System.Xml.XmlElement body = (System.Xml.XmlElement)nodes[0];
        nodes = body.GetElementsByTagName("h2");
        System.Xml.XmlElement h2 = (System.Xml.XmlElement)nodes[0];
        string decodedSnippet = h2.FirstChild.Value;
        AssertEquals("XHTML Encoding should have worked:", rawDocContent, decodedSnippet);
    }

    private sealed class AnonymousScorer() : IScorer
    {
        public void StartFragment(TextFragment newFragment)
        {
        }

        public float TokenScore => 0;

        public float FragmentScore => 1;

        public TokenStream Init(TokenStream tokenStream)
        {
            return null;
        }
    }

    public virtual void TestFieldSpecificHighlighting()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner26(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner26(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            string docMainText = "fred is one of the people";

            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term(FieldName, "fred")), Occur.Should);
            query.Add(new TermQuery(new Term("category", "people")), Occur.Should);

            // highlighting respects fieldnames used in query
            IScorer fieldSpecificScorer = null;
            if (mode == TestHighlightRunner.query)
            {
                fieldSpecificScorer = new QueryScorer(query.Build(), FieldName);
            }
            else if (mode == TestHighlightRunner.QueryTerm)
            {
                fieldSpecificScorer = new QueryTermScorer(query.Build(), "contents");
            }

            Highlighter fieldSpecificHighlighter = new Highlighter(new SimpleHTMLFormatter(), fieldSpecificScorer);
            fieldSpecificHighlighter.TextFragmenter = new NullFragmenter();
            string result = fieldSpecificHighlighter.GetBestFragment(pclass.analyzer, FieldName, docMainText);
            AssertEquals("Should match", result, "<B>fred</B> is one of the people");

            // highlighting does not respect fieldnames used in query
            IScorer fieldInSpecificScorer = null;
            if (mode == TestHighlightRunner.query)
            {
                fieldInSpecificScorer = new QueryScorer(query.Build(), null);
            }
            else if (mode == TestHighlightRunner.QueryTerm)
            {
                fieldInSpecificScorer = new QueryTermScorer(query.Build());
            }

            Highlighter fieldInSpecificHighlighter = new Highlighter(new SimpleHTMLFormatter(), fieldInSpecificScorer);
            fieldInSpecificHighlighter.TextFragmenter = new NullFragmenter();
            result = fieldInSpecificHighlighter.GetBestFragment(pclass.analyzer, FieldName, docMainText);
            AssertEquals("Should match", result, "<B>fred</B> is one of the <B>people</B>");

            pclass.reader.Dispose();
        }
    }

    protected virtual TokenStream TS2 => new AnonymousTokenStream();

    private sealed class AnonymousTokenStream : TokenStream
    {
        internal IEnumerator<Token> iter;
        internal IList<Token> lst;
        private readonly ICharTermAttribute termAtt;
        private readonly IPositionIncrementAttribute posIncrAtt;
        private readonly IOffsetAttribute offsetAtt;

        internal AnonymousTokenStream()
        {
            termAtt = AddAttribute<ICharTermAttribute>();
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
            offsetAtt = AddAttribute<IOffsetAttribute>();
            lst = new List<Token>();
            Token t;
            t = CreateToken("hi", 0, 2);
            t.PositionIncrement = 1;
            lst.Add(t);
            t = CreateToken("hispeed", 0, 8);
            t.PositionIncrement = 1;
            lst.Add(t);
            t = CreateToken("speed", 3, 8);
            t.PositionIncrement = 0;
            lst.Add(t);
            t = CreateToken("10", 8, 10);
            t.PositionIncrement = 1;
            lst.Add(t);
            t = CreateToken("foo", 11, 14);
            t.PositionIncrement = 1;
            lst.Add(t);
            iter = lst.GetEnumerator();
        }

        public override bool IncrementToken()
        {
            if (iter.MoveNext())
            {
                Token token = iter.Current;
                ClearAttributes();
                termAtt.SetEmpty().Append(token);
                posIncrAtt.PositionIncrement = token.PositionIncrement;
                offsetAtt.SetOffset(token.StartOffset, token.EndOffset);
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            base.Reset();
            iter = lst.GetEnumerator();
        }
    }

    // same token-stream as above, but the bigger token comes first this time
    protected virtual TokenStream TS2a => new AnonymousTokenStream1();

    private sealed class AnonymousTokenStream1 : TokenStream
    {
        internal IEnumerator<Token> iter;
        internal IList<Token> lst;
        private readonly ICharTermAttribute termAtt;
        private readonly IPositionIncrementAttribute posIncrAtt;
        private readonly IOffsetAttribute offsetAtt;

        internal AnonymousTokenStream1()
        {
            termAtt = AddAttribute<ICharTermAttribute>();
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
            offsetAtt = AddAttribute<IOffsetAttribute>();
            lst = new List<Token>();
            Token t;
            t = CreateToken("hispeed", 0, 8);
            t.PositionIncrement = 1;
            lst.Add(t);
            t = CreateToken("hi", 0, 2);
            t.PositionIncrement = 0;
            lst.Add(t);
            t = CreateToken("speed", 3, 8);
            t.PositionIncrement = 1;
            lst.Add(t);
            t = CreateToken("10", 8, 10);
            t.PositionIncrement = 1;
            lst.Add(t);
            t = CreateToken("foo", 11, 14);
            t.PositionIncrement = 1;
            lst.Add(t);
            iter = lst.GetEnumerator();
        }

        public override bool IncrementToken()
        {
            if (iter.MoveNext())
            {
                Token token = iter.Current;
                ClearAttributes();
                termAtt.SetEmpty().Append(token);
                posIncrAtt.PositionIncrement = token.PositionIncrement;
                offsetAtt.SetOffset(token.StartOffset, token.EndOffset);
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            base.Reset();
            iter = lst.GetEnumerator();
        }
    }

    public virtual void TestOverlapAnalyzer2()
    {
        TestHighlightRunner helper = new AnonymousTestHighlightRunner27(this);

        helper.Start();
    }

    private sealed class AnonymousTestHighlightRunner27(TestHighlighter pclass) : TestHighlightRunner
    {
        public override void Run()
        {
            string s = "Hi-Speed10 foo";

            Query query;
            Highlighter highlighter;
            string result;

            query = new TermQuery(new Term("text", "foo"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2, s, 3, "...");
            AssertEquals("Hi-Speed10 <B>foo</B>", result);

            query = new TermQuery(new Term("text", "10"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2, s, 3, "...");
            AssertEquals("Hi-Speed<B>10</B> foo", result);

            query = new TermQuery(new Term("text", "hi"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2, s, 3, "...");
            AssertEquals("<B>Hi</B>-Speed10 foo", result);

            query = new TermQuery(new Term("text", "speed"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2, s, 3, "...");
            AssertEquals("Hi-<B>Speed</B>10 foo", result);

            query = new TermQuery(new Term("text", "hispeed"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2, s, 3, "...");
            AssertEquals("<B>Hi-Speed</B>10 foo", result);

            BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
            booleanQuery.Add(new TermQuery(new Term("text", "hi")), Occur.Should);
            booleanQuery.Add(new TermQuery(new Term("text", "speed")), Occur.Should);

            query = booleanQuery.Build();
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2, s, 3, "...");
            AssertEquals("<B>Hi-Speed</B>10 foo", result);

            // ///////////////// same tests, just put the bigger overlapping token
            // first
            query = new TermQuery(new Term("text", "foo"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2a, s, 3, "...");
            AssertEquals("Hi-Speed10 <B>foo</B>", result);

            query = new TermQuery(new Term("text", "10"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2a, s, 3, "...");
            AssertEquals("Hi-Speed<B>10</B> foo", result);

            query = new TermQuery(new Term("text", "hi"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2a, s, 3, "...");
            AssertEquals("<B>Hi</B>-Speed10 foo", result);

            query = new TermQuery(new Term("text", "speed"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2a, s, 3, "...");
            AssertEquals("Hi-<B>Speed</B>10 foo", result);

            query = new TermQuery(new Term("text", "hispeed"));
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2a, s, 3, "...");
            AssertEquals("<B>Hi-Speed</B>10 foo", result);

            query = booleanQuery.Build();
            highlighter = GetHighlighter(query, "text", pclass);
            result = highlighter.GetBestFragments(pclass.TS2a, s, 3, "...");
            AssertEquals("<B>Hi-Speed</B>10 foo", result);
        }
    }

    private Directory dir2;
    private Analyzer a;

    public virtual void TestWeightedTermsWithDeletes()
    {
        MakeIndex();
        DeleteDocument();
        SearchIndex();
    }

    private void MakeIndex()
    {
        IndexWriter writer = new IndexWriter(dir1, new IndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)));
        writer.AddDocument(Doc("t_text1", "random words for highlighting tests del"));
        writer.AddDocument(Doc("t_text1", "more random words for second field del"));
        writer.AddDocument(Doc("t_text1", "random words for highlighting tests del"));
        writer.AddDocument(Doc("t_text1", "more random words for second field"));
        writer.ForceMerge(1);
        writer.Dispose();
    }

    private void DeleteDocument()
    {
        IndexWriter writer = new IndexWriter(dir1, new IndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)) { OpenMode = OpenMode.Append });
        writer.DeleteDocuments(new Term("t_text1", "del"));
        // To see negative idf, keep comment the following line
        // writer.forceMerge(1);
        writer.Dispose();
    }

    private void SearchIndex()
    {
        Query query = new TermQuery(new Term("t_text1", "random"));
        IndexReader reader = DirectoryReader.Open(dir1);
        IndexSearcher searcher = NewSearcher(reader);
        // This scorer can return negative idf -> null fragment
        IScorer scorer = new QueryTermScorer(query, searcher.IndexReader, "t_text1");
        // This scorer doesn't use idf (patch version)
        // Scorer scorer = new QueryTermScorer( query, "t_text1" );
        Highlighter h = new Highlighter(scorer);

        TopDocs hits = searcher.Search(query, 10);
        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            Document doc = searcher.GetStoredFields().GetDocument(hits.ScoreDocs[i].Doc);
            string result = h.GetBestFragment(a, "t_text1", doc.Get("t_text1"));
            if (Verbose)
                JavaSystem.Out.Println("result:" + result);
            AssertEquals("more <B>random</B> words for second field", result);
        }

        reader.Dispose();
    }

    /// <summary>
    /// We can highlight based on payloads. It's supported both via term vectors and MemoryIndex since
    /// Lucene 5.
    /// </summary>
    public virtual void TestPayloadQuery()
    {
        string text = "random words and words"; // "words" at positions 1 & 4

        Analyzer analyzer = new MockPayloadAnalyzer(); // sets payload to "pos: X" (where X is position #)
        using (IndexWriter writer = new IndexWriter(dir1, new IndexWriterConfig(analyzer)))
        {
            writer.DeleteAll();
            Document doc = new Document();

            doc.Add(new Field(FieldName, text, fieldType));
            writer.AddDocument(doc);
            writer.Commit();
        }

        using (IndexReader reader = DirectoryReader.Open(dir1))
        {
            Query query = new SpanPayloadCheckQuery(new SpanTermQuery(new Term(FieldName, "words")), Collections.SingletonList(new BytesRef("pos: 1"))); // just match the first "word" occurrence
            IndexSearcher searcher = NewSearcher(reader);
            QueryScorer scorer = new QueryScorer(query, searcher.IndexReader, FieldName);
            scorer.IsUsePayloads = true;
            Highlighter h = new Highlighter(scorer);

            TopDocs hits = searcher.Search(query, 10);
            AssertEquals(1, hits.ScoreDocs.Length);
            TokenStream stream = TokenSources.GetTokenStream(FieldName, searcher.IndexReader.GetTermVectors().Get(0), text, analyzer, -1);
            if (Random().NextBoolean())
            {
                stream = new CachingTokenFilter(stream); // conceals detection of TokenStreamFromTermVector
            }

            string result = h.GetBestFragment(stream, text);
            AssertEquals("random <B>words</B> and words", result); // only highlight first "word"
        }
    }

    public virtual void TestSortedNumericDocValuesRangeQuery()
    {
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("text", "compensation")), Occur.Must).Add(SortedNumericDocValuesField.NewSlowRangeQuery("date_of_review", 20190210L, 20260210L), Occur.Filter).Build();

        WeightedSpanTermExtractor extractor = new WeightedSpanTermExtractor();
        IDictionary<string, WeightedSpanTerm> terms = extractor.GetWeightedSpanTerms(query, 1, new CannedTokenStream(new Token("compensation", 0, 12)), "text");
        AssertTrue("Term 'compensation' should be extracted", terms.ContainsKey("compensation"));
    }

    public string HighlightTerm(string originalText, TokenGroup group)
    {
        if (group.TotalScore <= 0)
        {
            return originalText;
        }

        numHighlights++; // update stats used in assertions
        return "<B>" + originalText + "</B>";
    }

    public virtual void DoSearching(Query unReWrittenQuery)
    {
        Searcher = NewSearcher(reader);
        // for any multi-term queries to work (prefix, wildcard, range,fuzzy etc)
        // you must use a rewritten query!
        query = unReWrittenQuery.Rewrite(Searcher);
        if (Verbose)
            JavaSystem.Out.Println("Searching for: " + query.ToString(FieldName));
        hits = Searcher.Search(query, 1000);
    }

    public virtual void AssertExpectedHighlightCount(int maxNumFragmentsRequired, int expectedHighlights)
    {
        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            string text = Searcher.GetStoredFields().GetDocument(hits.ScoreDocs[i].Doc).Get(FieldName);
            TokenStream tokenStream = analyzer.GetTokenStream(FieldName, text);
            QueryScorer scorer = new QueryScorer(query, FieldName);
            Highlighter highlighter = new Highlighter(this, scorer);

            highlighter.TextFragmenter = new SimpleFragmenter(40);

            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, "...");
            if (Verbose)
                JavaSystem.Out.Println("\t" + result);

            AssertTrue("Failed to find correct number of highlights " + numHighlights + " found", numHighlights == expectedHighlights);
        }
    }

    public override void SetUp()
    {
        base.SetUp();

        // Not many use this setup:
        a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        dir1 = NewDirectory();

        // Most tests use this setup:
        analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true, MockTokenFilter.EnglishStopset);
        dir2 = NewDirectory();
        fieldType = Random().NextBoolean() ? FieldTypeTv : TextField.TypeStored;
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir2, iwc);

        foreach (string text in texts)
        {
            writer.AddDocument(Doc(FieldName, text));
        }

        // a few tests need other docs...:
        Document doc = new Document();
        doc.Add(new IntPoint(NumericFieldName, 1));
        doc.Add(new StoredField(NumericFieldName, 1));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new IntPoint(NumericFieldName, 3));
        doc.Add(new StoredField(NumericFieldName, 3));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new IntPoint(NumericFieldName, 5));
        doc.Add(new StoredField(NumericFieldName, 5));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new IntPoint(NumericFieldName, 7));
        doc.Add(new StoredField(NumericFieldName, 7));
        writer.AddDocument(doc);

        Document childDoc = Doc(FieldName, "child document");
        Document parentDoc = Doc(FieldName, "parent document");
        writer.AddDocuments(Arrays.AsList(childDoc, parentDoc));

        writer.ForceMerge(1);
        writer.Dispose();
        reader = DirectoryReader.Open(dir2);

        // Misc:
        numHighlights = 0;
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir1.Dispose();
        dir2.Dispose();
        base.TearDown();
    }

    private Document Doc(string name, string value)
    {
        Document d = new Document();
        d.Add(new Field(name, value, fieldType)); // fieldType is randomly chosen for term vectors in setUp
        return d;
    }

    private static Token CreateToken(string term, int start, int offset)
    {
        return new Token(term, start, offset);
    }
}

// ===================================================================
// ========== BEGIN TEST SUPPORTING CLASSES
// ========== THESE LOOK LIKE, WITH SOME MORE EFFORT THESE COULD BE
// ========== MADE MORE GENERALLY USEFUL.
// TODO - make synonyms all interchangeable with each other and produce
// a version that does hyponyms - the "is a specialised type of ...."
// so that car = audi, bmw and volkswagen but bmw != audi so different
// behaviour to synonyms
// ===================================================================
internal sealed class SynonymAnalyzer : Analyzer
{
    private Dictionary<string, string> synonyms;

    public SynonymAnalyzer(Dictionary<string, string> synonyms)
    {
        this.synonyms = synonyms;
    }

    /*
    * (non-Javadoc)
    *
    * @see org.apache.lucene.analysis.Analyzer#tokenStream(java.lang.String,
    *      java.io.Reader)
    */
    public override TokenStreamComponents CreateComponents(string arg0)
    {
        Tokenizer stream = new MockTokenizer(MockTokenizer.Simple, true);
        stream.AddAttribute<ICharTermAttribute>();
        stream.AddAttribute<IPositionIncrementAttribute>();
        stream.AddAttribute<IOffsetAttribute>();
        return new TokenStreamComponents(stream, new SynonymTokenizer(stream, synonyms));
    }
}

/// <summary>
/// Expands a token stream with synonyms (TODO - make the synonyms analyzed by choice of analyzer)
/// </summary>
internal sealed class SynonymTokenizer : TokenStream
{
    private readonly TokenStream realStream;
    private Token currentRealToken = null;
    private readonly Dictionary<string, string> synonyms;
    private string[] st = null;
    private int stIdx = 0;
    private readonly ICharTermAttribute realTermAtt;
    private readonly IPositionIncrementAttribute realPosIncrAtt;
    private readonly IOffsetAttribute realOffsetAtt;
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    private readonly IOffsetAttribute offsetAtt;

    public SynonymTokenizer(TokenStream realStream, Dictionary<string, string> synonyms)
    {
        this.realStream = realStream;
        this.synonyms = synonyms;
        realTermAtt = realStream.AddAttribute<ICharTermAttribute>();
        realPosIncrAtt = realStream.AddAttribute<IPositionIncrementAttribute>();
        realOffsetAtt = realStream.AddAttribute<IOffsetAttribute>();

        termAtt = AddAttribute<ICharTermAttribute>();
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
        offsetAtt = AddAttribute<IOffsetAttribute>();
    }

    public override bool IncrementToken()
    {
        if (currentRealToken == null)
        {
            bool next = realStream.IncrementToken();
            if (!next)
            {
                return false;
            }
            // Token nextRealToken = new Token(, offsetAtt.startOffset(), offsetAtt.endOffset());
            ClearAttributes();
            termAtt.CopyBuffer(realTermAtt.Buffer, 0, realTermAtt.Length);
            offsetAtt.SetOffset(realOffsetAtt.StartOffset, realOffsetAtt.EndOffset);
            posIncrAtt.PositionIncrement = realPosIncrAtt.PositionIncrement;

            string expansions = synonyms.GetValueOrDefault(realTermAtt.ToString());
            if (expansions == null)
            {
                return true;
            }

            st = expansions.Split(',', StringSplitOptions.RemoveEmptyEntries);
            stIdx = 0;
            if (stIdx < st.Length)
            {
                currentRealToken = new Token();
                currentRealToken.SetOffset(realOffsetAtt.StartOffset, realOffsetAtt.EndOffset);
                currentRealToken.CopyBuffer(realTermAtt.Buffer, 0, realTermAtt.Length);
            }

            return true;
        }
        else
        {
            string tok = st[stIdx++];
            ClearAttributes();
            termAtt.SetEmpty().Append(tok);
            offsetAtt.SetOffset(currentRealToken.StartOffset, currentRealToken.EndOffset);
            posIncrAtt.PositionIncrement = 0;
            if (stIdx >= st.Length)
            {
                currentRealToken = null;
                st = null;
                stIdx = 0;
            }

            return true;
        }
    }

    public override void Reset()
    {
        base.Reset();
        this.realStream.Reset();
        this.currentRealToken = null;
        this.st = null;
        this.stIdx = 0;
    }

    public override void End()
    {
        base.End();
        this.realStream.End();
    }

    public override void Dispose()
    {
        base.Dispose();
        this.realStream.Dispose();
    }
}

internal abstract class TestHighlightRunner
{
    internal static readonly int query = 0;
    internal static readonly int QueryTerm = 1;

    internal int mode = query;
    internal IFragmenter frag = new SimpleFragmenter(20);

    public virtual Highlighter GetHighlighter(Query query, string fieldName, IFormatter formatter)
    {
        return GetHighlighter(query, fieldName, formatter, true);
    }

    public virtual Highlighter GetHighlighter(Query query, string fieldName, IFormatter formatter, bool expanMultiTerm)
    {
        IScorer scorer;
        if (mode == TestHighlightRunner.query)
        {
            scorer = new QueryScorer(query, fieldName);
            if (!expanMultiTerm)
            {
                ((QueryScorer)scorer).IsExpandMultiTermQuery = false;
            }
        }
        else if (mode == QueryTerm)
        {
            scorer = new QueryTermScorer(query);
        }
        else
        {
            throw new Exception("Unknown highlight mode");
        }

        return new Highlighter(formatter, scorer);
    }

    internal virtual Highlighter GetHighlighter(WeightedTerm[] weightedTerms, IFormatter formatter)
    {
        if (mode == query)
        {
            return new Highlighter(formatter, new QueryScorer((WeightedSpanTerm[])weightedTerms));
        }
        else if (mode == QueryTerm)
        {
            return new Highlighter(formatter, new QueryTermScorer(weightedTerms));
        }
        else
        {
            throw new Exception("Unknown highlight mode");
        }
    }

    internal virtual void DoStandardHighlights(Analyzer analyzer, IndexSearcher searcher, TopDocs hits, Query query, IFormatter formatter)
    {
        DoStandardHighlights(analyzer, searcher, hits, query, formatter, false);
    }

    internal virtual void DoStandardHighlights(Analyzer analyzer, IndexSearcher searcher, TopDocs hits, Query query, IFormatter formatter, bool expandMT)
    {
        TermVectors termVectors = searcher.IndexReader.GetTermVectors();
        for (int i = 0; i < hits.TotalHits.Value; i++)
        {
            int docId = hits.ScoreDocs[i].Doc;
            Document doc = searcher.GetStoredFields().GetDocument(docId);
            string text = doc.Get(TestHighlighter.FieldName);
            int maxNumFragmentsRequired = 2;
            string fragmentSeparator = "...";
            IScorer scorer = null;
            TokenStream tokenStream = TokenSources.GetTokenStream(TestHighlighter.FieldName, termVectors.Get(docId), text, analyzer, -1);
            if (mode == TestHighlightRunner.query)
            {
                scorer = new QueryScorer(query);
            }
            else if (mode == QueryTerm)
            {
                scorer = new QueryTermScorer(query);
            }

            Highlighter highlighter = new Highlighter(formatter, scorer);
            highlighter.TextFragmenter = frag;
            string result = highlighter.GetBestFragments(tokenStream, text, maxNumFragmentsRequired, fragmentSeparator);
            if (LuceneTestCase.Verbose)
                JavaSystem.Out.Println("\t" + result);
        }
    }

    public abstract void Run();

    internal virtual void Start()
    {
        if (LuceneTestCase.Verbose)
            JavaSystem.Out.Println("Run QueryScorer");
        Run();
        if (LuceneTestCase.Verbose)
            JavaSystem.Out.Println("Run QueryTermScorer");
        mode = QueryTerm;
        Run();
    }
}
