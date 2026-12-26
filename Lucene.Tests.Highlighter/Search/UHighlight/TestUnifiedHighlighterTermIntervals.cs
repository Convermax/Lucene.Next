using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Intervals;
using Lucene.Tests.Index;
using HighlightFlag = Lucene.Search.UHighlight.UnifiedHighlighter.HighlightFlag;

namespace Lucene.Search.UHighlight;

public abstract class TestUnifiedHighlighterTermIntervals : UnifiedHighlighterTestBase
{
    public TestUnifiedHighlighterTermIntervals(FieldType fieldType) : base(fieldType)
    {
    }

    internal static UnifiedHighlighter RandomUnifiedHighlighter(IndexSearcher searcher, Analyzer indexAnalyzer)
    {
        return TestUnifiedHighlighter.RandomUnifiedHighlighter(searcher, indexAnalyzer, EnumSet<HighlightFlag>.NoneOf(typeof(HighlightFlag)), null);
    }

    private UnifiedHighlighter RandomUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder)
    {
        return TestUnifiedHighlighter.RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.NoneOf(typeof(HighlightFlag)), null);
    }

    //
    //  Tests below were ported from the PostingsHighlighter. Possibly augmented.  Far below are newer
    // tests.
    //
    public virtual void TestBasics()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);
        body.SetStringValue("Highlighting the first term. Hope it works.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("Just a test <b>highlighting</b> from postings. ", snippets[0]);
        AssertEquals("<b>Highlighting</b> the first term. ", snippets[1]);
        ir.Dispose();
    }

    public virtual void TestFormatWithMatchExceedingContentLength2()
    {
        string bodyText = "123 TEST 01234 TEST";

        string[] snippets = FormatWithMatchExceedingContentLength(bodyText);

        AssertEquals(1, snippets.Length);
        AssertEquals("123 <b>TEST</b> 01234 TE", snippets[0]);
    }

    public virtual void TestFormatWithMatchExceedingContentLength3()
    {
        string bodyText = "123 5678 01234 TEST TEST";

        string[] snippets = FormatWithMatchExceedingContentLength(bodyText);

        AssertEquals(1, snippets.Length);
        AssertEquals("123 5678 01234 TE", snippets[0]);
    }

    public virtual void TestFormatWithMatchExceedingContentLength()
    {
        string bodyText = "123 5678 01234 TEST";

        string[] snippets = FormatWithMatchExceedingContentLength(bodyText);

        AssertEquals(1, snippets.Length);
        // LUCENE-5166: no snippet
        AssertEquals("123 5678 01234 TE", snippets[0]);
    }

    private string[] FormatWithMatchExceedingContentLength(string bodyText)
    {
        int maxLength = 17;

        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Field body = new Field("body", bodyText, fieldType);

        Document doc = new Document();
        doc.Add(body);

        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);

        Query query = new IntervalQuery("body", Intervals.Term("test"));

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);

        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(maxLength);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        ir.Dispose();
        return snippets;
    }

    // simple test highlighting last word.
    public virtual void TestHighlightLastWord()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(1, snippets.Length);
        AssertEquals("This is a <b>test</b>", snippets[0]);

        ir.Dispose();
    }

    // simple test with one sentence documents.
    public virtual void TestOneSentence()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test.");
        iw.AddDocument(doc);
        body.SetStringValue("Test a one sentence document.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);
        ir.Dispose();
    }

    // simple test with multiple values that make a result longer than maxLength.
    public virtual void TestMaxLengthWithMultivalue()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();
        string value = "This is a multivalued field. Sentencetwo field.";
        doc.Add(new Field("body", value, fieldType));
        doc.Add(new Field("body", value, fieldType));
        doc.Add(new Field("body", value, fieldType));

        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(value.Length * 2 + 1);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new IntervalQuery("body", Intervals.Term("field"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 10);
        AssertEquals(1, snippets.Length);
        string highlightedValue = "This is a multivalued <b>field</b>. Sentencetwo <b>field</b>.";
        AssertEquals(highlightedValue + "... " + highlightedValue, snippets[0]);
        ir.Dispose();
    }

    public virtual void TestMultipleTerms()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);
        body.SetStringValue("Highlighting the first term. Hope it works.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Or(Intervals.Term("highlighting"), Intervals.Term("just"), Intervals.Term("first")));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("<b>Just</b> a test <b>highlighting</b> from postings. ", snippets[0]);
        AssertEquals("<b>Highlighting</b> the <b>first</b> term. ", snippets[1]);
        ir.Dispose();
    }

    public virtual void TestMultiplePassages()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);
        body.SetStringValue("This test is another test. Not a good sentence. Test test test test.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>. Just a <b>test</b> highlighting from postings. ", snippets[0]);
        AssertEquals("This <b>test</b> is another <b>test</b>. ... <b>Test</b> <b>test</b> <b>test</b> <b>test</b>.", snippets[1]);
        ir.Dispose();
    }

    public virtual void TestBuddhism()
    {
        string text = "This eight-volume set brings together seminal papers in Buddhist studies from a vast " + "range of academic disciplines published over the last forty years. With a new introduction " + "by the editor, this collection is a unique and unrivalled research resource for both " + "student and scholar. Coverage includes: - Buddhist origins; early history of Buddhism in " + "South and Southeast Asia - early Buddhist Schools and Doctrinal History; Theravada Doctrine " + "- the Origins and nature of Mahayana Buddhism; some Mahayana religious topics - Abhidharma " + "and Madhyamaka - Yogacara, the Epistemological tradition, and Tathagatagarbha - Tantric " + "Buddhism (Including China and Japan); Buddhism in Nepal and Tibet - Buddhism in South and " + "Southeast Asia, and - Buddhism in China, East Asia, and Japan.";
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", text, fieldType);
        Document document = new Document();
        document.Add(body);
        iw.AddDocument(document);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Query query = new IntervalQuery("body", Intervals.Phrase("buddhist", "origins"));
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHighlightPhrasesStrictly(false);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        //  highlighter.getFlags("body").containsAll(EnumSet.of(HighlightFlag.WEIGHT_MATCHES,
        // HighlightFlag.PHRASES))) {
        // assertTrue(snippets[0] + " " + query, snippets[0].contains("<b>Buddhist origins</b>"));
        AssertTrue(snippets[0], snippets[0].Contains("<b>Buddhist</b> <b>origins</b>"));
        ir.Dispose();
    }

    public virtual void TestCuriousGeorge()
    {
        string text = "It’s the formula for success for preschoolers—Curious George and fire trucks! " + "Curious George and the Firefighters is a story based on H. A. and Margret Rey’s " + "popular primate and painted in the original watercolor and charcoal style. " + "Firefighters are a famously brave lot, but can they withstand a visit from one curious monkey?";
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", text, fieldType);
        Document document = new Document();
        document.Add(body);
        iw.AddDocument(document);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Query query = new IntervalQuery("body", Intervals.Phrase("curious", "george"));
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHighlightPhrasesStrictly(false);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertFalse(snippets[0].Contains("<b>Curious</b>Curious"));
        string snippet = "<b>Curious((</b> <b>)| )?George</b>";
        int matches = Regex.Matches(snippets[0], snippet).Count;

        AssertEquals(query + " is looking for " + snippet + " at " + snippets[0], 2, matches);
        ir.Dispose();
    }

    public virtual void TestCambridgeMA()
    {
        using StreamReader r = new StreamReader(typeof(TestUnifiedHighlighterTermIntervals).Assembly.GetManifestResourceStream("Lucene.Search.UHighlight.CambridgeMA.utf8"), Encoding.UTF8);
        string text = r.ReadLine();
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Field body = new Field("body", text, fieldType);
        Document document = new Document();
        document.Add(body);
        iw.AddDocument(document);
        IndexReader ir = iw.GetReader();
        try
        {
            iw.Dispose();
            IndexSearcher searcher = NewSearcher(ir);
            Query query = new IntervalQuery("body", Intervals.Unordered(Intervals.Term("porter"), Intervals.Term("square"), Intervals.Term("massachusetts")));
            TopDocs topDocs = searcher.Search(query, 10);
            AssertEquals(1, topDocs.TotalHits.Value);
            UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(int.MaxValue - 1);
            UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
            string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
            AssertEquals(1, snippets.Length);
            AssertTrue(snippets[0].Contains("<b>Square</b>"));
            AssertTrue(snippets[0].Contains("<b>Porter</b>"));
        }
        finally
        {
            ir.Dispose();
        }
    }

    public virtual void TestPassageRanking()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test.  Just highlighting from postings. This is also a much sillier test.  Feel free to test test test test test test test.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertEquals("This is a <b>test</b>.  ... Feel free to <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b>.", snippets[0]);
        ir.Dispose();
    }

    public virtual void TestBooleanMustNot()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "This sentence has both terms.  This sentence has only terms.", fieldType);
        Document document = new Document();
        document.Add(body);
        iw.AddDocument(document);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(ir);

        Query query = new IntervalQuery("body", Intervals.NotContaining(Intervals.Term("terms"), Intervals.Term("both")));
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(int.MaxValue - 1);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertFalse(snippets[0].Contains("<b>both</b>"));
        AssertTrue(snippets[0].Contains("<b>terms</b>"));
        ir.Dispose();
    }

    public virtual void TestHighlightAllText()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test.  Just highlighting from postings. This is also a much sillier test.  Feel free to test test test test test test test.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(1000).WithBreakIterator(() => new WholeBreakIterator());
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new IntervalQuery("body", Intervals.Term("test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertEquals("This is a <b>test</b>.  Just highlighting from postings. This is also a much sillier <b>test</b>.  Feel free to <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b>.", snippets[0]);
        ir.Dispose();
    }

    public virtual void TestSpecificDocIDs()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);
        body.SetStringValue("Highlighting the first term. Hope it works.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        ScoreDoc[] hits = topDocs.ScoreDocs;
        int[] docIDs = new int[2];
        docIDs[0] = hits[0].Doc;
        docIDs[1] = hits[1].Doc;
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 1 }).GetValueOrDefault("body");
        AssertEquals(2, snippets.Length);
        AssertEquals("Just a test <b>highlighting</b> from postings. ", snippets[0]);
        AssertEquals("<b>Highlighting</b> the first term. ", snippets[1]);
        ir.Dispose();
    }

    public virtual void TestCustomFieldValueSource()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();
        string text = "This is a test.  Just highlighting from postings. This is also a much sillier test.  Feel free to test test test test test test test.";
        Field body = new Field("body", text, fieldType);
        doc.Add(body);
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = new AnonymousUnifiedHighlighter(text, uhBuilder);

        Query query = new IntervalQuery("body", Intervals.Term("test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertEquals("This is a <b>test</b>.  Just highlighting from postings. This is also a much sillier <b>test</b>.  Feel free to <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b>.", snippets[0]);
        ir.Dispose();
    }

    private sealed class AnonymousUnifiedHighlighter(string text, UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
    {
        protected override IList<string[]> LoadFieldValues(string[] fields, DocIdSetIterator docIter, int cacheCharsThreshold)
        {
            if (Asserts.Enabled && !(fields.Length == 1))
                throw new InvalidOperationException("fields.Length==1");
            if (Asserts.Enabled && !(docIter.Cost == 1))
                throw new InvalidOperationException("docIter.Cost==1");
            docIter.NextDoc();
            return Collections.SingletonList(new string[] { text });
        }

        protected override BreakIterator GetBreakIterator(string field)
        {
            return new WholeBreakIterator();
        }
    }

    /// <summary>
    /// Make sure highlighter returns first N sentences if there were no hits.
    /// </summary>
    public virtual void TestEmptyHighlights()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();

        Field body = new Field("body", "test this is.  another sentence this test has.  far away is that planet.", fieldType);
        doc.Add(body);
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        int[] docIDs = new int[] { 0 };
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals("test this is.  another sentence this test has.  ", snippets[0]);
        ir.Dispose();
    }

    /// <summary>
    /// Not empty but nothing analyzes. Ensures we address null term-vectors.
    /// </summary>
    public virtual void TestNothingAnalyzes()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();
        doc.Add(new Field("body", " ", fieldType)); // just a space! (thus not empty)
        doc.Add(NewTextField("id", "id", Field.Store.Yes));
        iw.AddDocument(doc);

        doc = new Document();
        doc.Add(new Field("body", "something", fieldType));
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        int docID = searcher.Search(new TermQuery(new Term("id", "id")), 1).ScoreDocs[0].Doc;
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        int[] docIDs = new int[1];
        docIDs[0] = docID;
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals(" ", snippets[0]);
        ir.Dispose();
    }

    /// <summary>
    /// Make sure highlighter we can customize how empty highlight is returned.
    /// </summary>
    public virtual void TestCustomEmptyHighlights()
    {
        indexAnalyzer.SetPositionIncrementGap(10);
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();

        Field body = new Field("body", "test this is.  another sentence this test has.  far away is that planet.", fieldType);
        doc.Add(body);
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxNoHighlightPassages(0); // don't want any default summary
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        int[] docIDs = new int[] { 0 };
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertNull(snippets[0]);
        ir.Dispose();
    }

    /// <summary>
    /// Make sure highlighter returns whole text when there are no hits and BreakIterator is null.
    /// </summary>
    public virtual void TestEmptyHighlightsWhole()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();

        Field body = new Field("body", "test this is.  another sentence this test has.  far away is that planet.", fieldType);
        doc.Add(body);
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithBreakIterator(() => new WholeBreakIterator()).Build();
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        int[] docIDs = new int[] { 0 };
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals("test this is.  another sentence this test has.  far away is that planet.", snippets[0]);
        ir.Dispose();
    }

    /// <summary>
    /// Make sure highlighter is OK with entirely missing field.
    /// </summary>
    public virtual void TestFieldIsMissing()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();

        Field body = new Field("body", "test this is.  another sentence this test has.  far away is that planet.", fieldType);
        doc.Add(body);
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new IntervalQuery("bogus", Intervals.Term("highlighting"));
        int[] docIDs = new int[] { 0 };
        string[] snippets = highlighter.HighlightFields(new string[] { "bogus" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("bogus");
        AssertEquals(1, snippets.Length);
        AssertNull(snippets[0]);
        ir.Dispose();
    }

    public virtual void TestFieldIsJustSpace()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();
        doc.Add(new Field("body", "   ", fieldType));
        doc.Add(NewTextField("id", "id", Field.Store.Yes));
        iw.AddDocument(doc);

        doc = new Document();
        doc.Add(new Field("body", "something", fieldType));
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        int docID = searcher.Search(new TermQuery(new Term("id", "id")), 1).ScoreDocs[0].Doc;

        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        int[] docIDs = new int[1];
        docIDs[0] = docID;
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals("   ", snippets[0]);
        ir.Dispose();
    }

    public virtual void TestFieldIsEmptyString()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();
        doc.Add(new Field("body", "", fieldType));
        doc.Add(NewTextField("id", "id", Field.Store.Yes));
        iw.AddDocument(doc);

        doc = new Document();
        doc.Add(new Field("body", "something", fieldType));
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        int docID = searcher.Search(new TermQuery(new Term("id", "id")), 1).ScoreDocs[0].Doc;

        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        int[] docIDs = new int[1];
        docIDs[0] = docID;
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertNull(snippets[0]);
        ir.Dispose();
    }

    public virtual void TestMultipleDocs()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            string content = "the answer is " + i;
            if ((i & 1) == 0)
            {
                content += " some more terms";
            }

            doc.Add(new Field("body", content, fieldType));
            doc.Add(NewStringField("id", "" + i, Field.Store.Yes));
            iw.AddDocument(doc);

            if (Random().NextInt(10) == 2)
            {
                iw.Commit();
            }
        }

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithCacheFieldValCharsThreshold(Random().NextInt(10) * 10); // 0 thru 90 intervals of 10
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new IntervalQuery("body", Intervals.Term("answer"));
        TopDocs hits = searcher.Search(query, numDocs);
        AssertEquals(numDocs, hits.TotalHits.Value);

        string[] snippets = highlighter.Highlight("body", query, hits);
        AssertEquals(numDocs, snippets.Length);
        for (int hit = 0; hit < numDocs; hit++)
        {
            Document doc = searcher.GetStoredFields().GetDocument(hits.ScoreDocs[hit].Doc);
            int id = int.Parse(doc.Get("id"), CultureInfo.InvariantCulture);
            string expected = "the <b>answer</b> is " + id;
            if ((id & 1) == 0)
            {
                expected += " some more terms";
            }

            AssertEquals(expected, snippets[hit]);
        }

        ir.Dispose();
    }

    public virtual void TestEncode()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from <i>postings</i>. Feel free to ignore.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithFormatter(new DefaultPassageFormatter("<b>", "</b>", "... ", true)).Build();

        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(1, snippets.Length);
        AssertEquals("Just a test <b>highlighting</b> from &lt;i&gt;postings&lt;&#x2F;i&gt;. ", snippets[0]);
        ir.Dispose();
    }

    // LUCENE-4906
    public virtual void TestObjectFormatter()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithFormatter(new AnonymousPassageFormatter()).Build();

        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        int[] docIDs = new int[1];
        docIDs[0] = topDocs.ScoreDocs[0].Doc;
        Dictionary<string, object[]> snippets = highlighter.HighlightFieldsAsObjects(new string[] { "body" }, query, docIDs, new int[] { 1 });
        object[] bodySnippets = snippets.GetValueOrDefault("body");
        AssertEquals(1, bodySnippets.Length);
        AssertTrue(Arrays.Equals(new string[] { "blah blah", "Just a test <b>highlighting</b> from postings. " }, (string[])bodySnippets[0]));
        ir.Dispose();
    }

    private sealed class AnonymousPassageFormatter() : PassageFormatter
    {
        internal PassageFormatter defaultFormatter = new DefaultPassageFormatter();

        public override string[] Format(Passage[] passages, string content)
        {
            // Just turns the String snippet into a length 2
            // array of String
            return new string[] { "blah blah", defaultFormatter.Format(passages, content).ToString() };
        }
    }

    private IndexReader IndexSomeFields()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        FieldType ft = new FieldType();
        ft.IndexOptions = IndexOptions.None;
        ft.IsTokenized = false;
        ft.IsStored = true;
        ft.Freeze();

        Field title = new Field("title", "", fieldType);
        Field text = new Field("text", "", fieldType);
        Field category = new Field("category", "", fieldType);

        Document doc = new Document();
        doc.Add(title);
        doc.Add(text);
        doc.Add(category);
        title.SetStringValue("This is the title field.");
        text.SetStringValue("This is the text field. You can put some text if you want.");
        category.SetStringValue("This is the category field.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();
        return ir;
    }

    public virtual void TestMatchesSlopBug()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();
        Query query = new IntervalQuery("title", Intervals.Maxgaps(Random().NextBoolean() ? 1 : 2, Intervals.Ordered(Intervals.Term("this"), Intervals.Term("is"), Intervals.Term("the"), Intervals.Term("field"))));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("title", query, topDocs, 10);
        AssertEquals(1, snippets.Length);
        // All flags are enabled.
        AssertEquals("" + highlighter.GetFlags("title"), Enum.GetValues<HighlightFlag>().Length, highlighter.GetFlags("title").Count);
        AssertEquals("" + highlighter.GetFlags("title"), "<b>This</b> <b>is</b> <b>the</b> title <b>field</b>.", snippets[0]);
        ir.Dispose();
    }

    public virtual void TestNotReanalyzed()
    {
        if (fieldType == reanalysisType)
        {
            return; // we're testing the *other* cases
        }

        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, new AnonymousAnalyzer());
        Query query = new IntervalQuery("body", Intervals.Term("highlighting"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(1, snippets.Length);
        AssertEquals("Just a test <b>highlighting</b> from postings. ", snippets[0]);

        ir.Dispose();
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            throw new InvalidOperationException("shouldn't be called");
        }
    }
}

public class TestUnifiedHighlighterTermIntervalsPostings : TestUnifiedHighlighterTermIntervals
{
    public TestUnifiedHighlighterTermIntervalsPostings() : base(postingsType)
    {
    }
}

public class TestUnifiedHighlighterTermIntervalsTermVectors : TestUnifiedHighlighterTermIntervals
{
    public TestUnifiedHighlighterTermIntervalsTermVectors() : base(tvType)
    {
    }
}

public class TestUnifiedHighlighterTermIntervalsPostingsWithTV : TestUnifiedHighlighterTermIntervals
{
    public TestUnifiedHighlighterTermIntervalsPostingsWithTV() : base(postingsWithTvType)
    {
    }
}

public class TestUnifiedHighlighterTermIntervalsAnalysis : TestUnifiedHighlighterTermIntervals
{
    public TestUnifiedHighlighterTermIntervalsAnalysis() : base(reanalysisType)
    {
    }
}
