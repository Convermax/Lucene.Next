using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Index;
using Lucene.Util;
using HighlightFlag = Lucene.Search.UHighlight.UnifiedHighlighter.HighlightFlag;

namespace Lucene.Search.UHighlight;

/// <summary>
/// Some tests that highlight wildcard, fuzzy, etc queries.
/// </summary>
public abstract class TestUnifiedHighlighterMTQ : UnifiedHighlighterTestBase
{
    public TestUnifiedHighlighterMTQ(FieldType fieldType) : base(fieldType)
    {
    }

    public virtual void TestWildcards()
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
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        Query query = new WildcardQuery(new Term("body", "te*"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = uhBuilder.Build().Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // disable MTQ; won't highlight
        snippets = uhBuilder.WithHandleMultiTermQuery(false).Build().Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        // wrong field
        BooleanQuery bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(new WildcardQuery(new Term("bogus", "te*")), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = uhBuilder.WithHandleMultiTermQuery(true).Build().Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    private UnifiedHighlighter RandomUnifiedHighlighter(IndexSearcher searcher, Analyzer indexAnalyzer)
    {
        return TestUnifiedHighlighter.RandomUnifiedHighlighter(searcher, indexAnalyzer, EnumSet<HighlightFlag>.Of(HighlightFlag.MultiTermQuery), null);
    }

    private UnifiedHighlighter RandomUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder)
    {
        return TestUnifiedHighlighter.RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.Of(HighlightFlag.MultiTermQuery), null);
    }

    public virtual void TestOnePrefix()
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
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        // wrap in a BoostQuery to also show we see inside it
        Query query = new BoostQuery(new PrefixQuery(new Term("body", "te")), 2.0F);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // wrong field
        BooleanQuery bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(new PrefixQuery(new Term("bogus", "te")), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = uhBuilder.WithFieldMatcher(null).Build().Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestOneRegexp()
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
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new RegexpQuery(new Term("body", "te.*"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // wrong field
        BooleanQuery bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(new RegexpQuery(new Term("bogus", "te.*")), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = uhBuilder.WithFieldMatcher(null).Build().Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestFuzzy()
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
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new FuzzyQuery(new Term("body", "tets"), 1);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // with prefix
        query = new FuzzyQuery(new Term("body", "tets"), 1, 2);
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // with zero max edits
        query = new FuzzyQuery(new Term("body", "test"), 0, 2);
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // wrong field
        BooleanQuery bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(new FuzzyQuery(new Term("bogus", "tets"), 1), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = uhBuilder.WithFieldMatcher(null).Build().Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestRanges()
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
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = TermRangeQuery.NewStringRange("body", "ta", "tf", true, true);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // null start
        query = TermRangeQuery.NewStringRange("body", null, "tf", true, true);
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This <b>is</b> <b>a</b> <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> <b>a</b> <b>one</b> <b>sentence</b> <b>document</b>.", snippets[1]);

        // null end
        query = TermRangeQuery.NewStringRange("body", "ta", null, true, true);
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("<b>This</b> is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // exact start inclusive
        query = TermRangeQuery.NewStringRange("body", "test", "tf", true, true);
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // exact end inclusive
        query = TermRangeQuery.NewStringRange("body", "ta", "test", true, true);
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // exact start exclusive
        BooleanQuery bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(TermRangeQuery.NewStringRange("body", "test", "tf", false, true), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        // exact end exclusive
        bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(TermRangeQuery.NewStringRange("body", "ta", "test", true, false), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        // wrong field
        bq = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(TermRangeQuery.NewStringRange("bogus", "ta", "tf", true, true), Occur.Should).Build();
        topDocs = searcher.Search(bq, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = uhBuilder.WithFieldMatcher(null).Build().Highlight("body", bq, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestWildcardInBoolean()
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
        BooleanQuery query = new BooleanQuery.Builder().Add(new WildcardQuery(new Term("body", "te*")), Occur.Should).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        // must not
        query = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(new WildcardQuery(new Term("bogus", "te*")), Occur.MustNot).Build();
        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a test.", snippets[0]);
        AssertEquals("Test a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestWildcardInFiltered()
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
        BooleanQuery query = new BooleanQuery.Builder().Add(new WildcardQuery(new Term("body", "te*")), Occur.Must).Add(new TermQuery(new Term("body", "test")), Occur.Filter).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestWildcardInConstantScore()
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
        ConstantScoreQuery query = new ConstantScoreQuery(new WildcardQuery(new Term("body", "te*")));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestWildcardInDisjunctionMax()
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
        DisjunctionMaxQuery query = new DisjunctionMaxQuery(Collections.Singleton(new WildcardQuery(new Term("body", "te*"))), 0);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestSpanWildcard()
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
        Query query = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("body", "te*")));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestSpanOr()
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
        SpanQuery childQuery = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("body", "te*")));
        Query query = new SpanOrQuery(new SpanQuery[] { childQuery });
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestSpanNear()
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
        SpanQuery childQuery = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("body", "te*")));
        Query query = new SpanNearQuery(new SpanQuery[] { childQuery, childQuery }, 0, false);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestSpanNot()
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
        SpanQuery include = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("body", "te*")));
        SpanQuery exclude = new SpanTermQuery(new Term("body", "bogus"));
        Query query = new SpanNotQuery(include, exclude);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestSpanPositionCheck()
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
        SpanQuery childQuery = new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term("body", "te*")));
        Query query = new SpanFirstQuery(childQuery, 1000000);
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("This is a <b>test</b>.", snippets[0]);
        AssertEquals("<b>Test</b> a one sentence document.", snippets[1]);

        ir.Dispose();
    }

    /// <summary>
    /// Runs a query with two MTQs and confirms the formatter can tell which query matched which hit.
    /// </summary>
    public virtual void TestWhichMTQMatched()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("Test a one sentence document.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        // use a variety of common MTQ types
        BooleanQuery query = new BooleanQuery.Builder().Add(new PrefixQuery(new Term("body", "te")), Occur.Should).Add(new WildcardQuery(new Term("body", "*one*")), Occur.Should).Add(new FuzzyQuery(new Term("body", "zentence~")), Occur.Should).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(1, snippets.Length);

        // Default formatter just bolds each hit:
        AssertEquals("<b>Test</b> a <b>one</b> <b>sentence</b> document.", snippets[0]);

        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);

        // Now use our own formatter, that also stuffs the
        // matching term's text into the result:
        highlighter = new AnonymousUnifiedHighlighter(uhBuilder);

        AssertEquals(1, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(1, snippets.Length);

        // All flags are enabled.
        AssertEquals("" + highlighter.GetFlags("body"), Enum.GetValues<HighlightFlag>().Length, highlighter.GetFlags("body").Count);
        AssertEquals("" + highlighter.GetFlags("title"), "<b>Test(body:te*)</b> a <b>one(body:*one*)</b> <b>sentence(sentence)</b> document.", snippets[0]);
        ir.Dispose();
    }

    private sealed class AnonymousUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
    {
        protected internal override PassageFormatter GetFormatter(string field)
        {
            return new AnonymousPassageFormatter();
        }

        private sealed class AnonymousPassageFormatter() : PassageFormatter
        {
            public override object Format(Passage[] passages, string content)
            {
                // Copied from DefaultPassageFormatter, but
                // tweaked to include the matched term:
                StringBuilder sb = new StringBuilder();
                int pos = 0;
                foreach (Passage passage in passages)
                {
                    // don't add ellipsis if its the first one, or if its connected.
                    if (passage.StartOffset > pos && pos > 0)
                    {
                        sb.Append("... ");
                    }

                    pos = passage.StartOffset;
                    for (int i = 0; i < passage.NumMatches; i++)
                    {
                        int start = passage.MatchStarts[i];
                        int end = passage.MatchEnds[i];
                        // its possible to have overlapping terms
                        if (start > pos)
                        {
                            sb.AppendFromTo(content, pos, start);
                        }

                        if (end > pos)
                        {
                            sb.Append("<b>");
                            sb.AppendFromTo(content, Math.Max(pos, start), end);
                            sb.Append('(');
                            sb.Append(passage.MatchTerms[i].Utf8ToString());
                            sb.Append(')');
                            sb.Append("</b>");
                            pos = end;
                        }
                    }
                    // its possible a "term" from the analyzer could span a sentence boundary.
                    sb.AppendFromTo(content, pos, Math.Max(pos, passage.EndOffset));
                    pos = passage.EndOffset;
                }

                return sb.ToString();
            }
        }
    }

    //
    //  All tests below were *not* ported from the PostingsHighlighter; they are new to the U.H.
    //
    public virtual void TestWithMaxLen()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("Alpha Bravo foo foo foo. Foo foo Alpha Bravo"); // 44 char long, 2 sentences
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(25); // a little past first sentence
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);

        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "alpha")), Occur.Must).Add(new PrefixQuery(new Term("body", "bra")), Occur.Must).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2); // ask for 2 but we'll only get 1
        AssertArrayEquals(new string[] { "<b>Alpha</b> <b>Bravo</b> foo foo foo. " }, snippets);

        ir.Dispose();
    }

    public virtual void TestWithMaxLenAndMultipleWildcardMatches()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        // tests interleaving of multiple wildcard matches with the CompositePostingsEnum
        // In this case the CompositePostingsEnum will have an underlying PostingsEnum that jumps form
        // pos 1 to 9 for bravo
        // and a second with position 2 for Bravado
        body.SetStringValue("Alpha Bravo Bravado foo foo foo. Foo foo Alpha Bravo");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(32); // a little past first sentence
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);

        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "alpha")), Occur.Must).Add(new PrefixQuery(new Term("body", "bra")), Occur.Must).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2); // ask for 2 but we'll only get 1
        AssertArrayEquals(new string[] { "<b>Alpha</b> <b>Bravo</b> <b>Bravado</b> foo foo foo." }, snippets);

        ir.Dispose();
    }

    public virtual void TestTokenStreamIsClosed()
    {
        // note: test is a derivative of testWithMaxLen()
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("Alpha Bravo foo foo foo. Foo foo Alpha Bravo");
        if (Random().NextBoolean())
        { // sometimes add a 2nd value (maybe matters?)
            doc.Add(new Field("body", "2nd value Alpha Bravo", fieldType));
        }

        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        // use this buggy Analyzer at highlight time
        Analyzer buggyAnalyzer = new AnonymousAnalyzer();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, buggyAnalyzer).WithHandleMultiTermQuery(true);
        if (Rarely())
        {
            uhBuilder = uhBuilder.WithMaxLength(25); // a little past first sentence
        }

        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);

        bool hasClauses = false;
        BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder();
        if (Random().NextBoolean())
        {
            hasClauses = true;
            queryBuilder.Add(new TermQuery(new Term("body", "alpha")), Occur.Must);
        }

        if (!hasClauses || Random().NextBoolean())
        {
            queryBuilder.Add(new PrefixQuery(new Term("body", "bra")), Occur.Must);
        }

        BooleanQuery query = queryBuilder.Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        try
        {
            highlighter.Highlight("body", query, topDocs, 2);
            // don't even care what the results are; just want to test exception behavior
            if (fieldType == reanalysisType)
            {
                Fail("Expecting EXPECTED IOException");
            }
        }
        catch (Exception e)
        {
            if (!e.GetMessage().Contains("EXPECTED"))
            {
                throw;
            }
        }

        ir.Dispose();

        // Now test we can get the tokenStream without it puking due to IllegalStateException for not
        // calling close()
        using (TokenStream ts = buggyAnalyzer.GetTokenStream("body", "anything"))
        {
            ts.Reset(); // hopefully doesn't throw
            // don't call incrementToken; we know it's buggy ;-)
        }
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer buggyTokenizer = new AnonymousTokenizer();
            return new TokenStreamComponents(buggyTokenizer);
        }

        private sealed class AnonymousTokenizer() : Tokenizer
        {
            public override bool IncrementToken()
            {
                throw new IOException("EXPECTED");
            }
        }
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

        Query query = new PrefixQuery(new Term("body", "nonexistent"));
        int[] docIDs = new int[1];
        docIDs[0] = docID;
        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIDs, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals(" ", snippets[0]);

        ir.Dispose();
    }

    public virtual void TestMultiSegment()
    {
        // If we incorrectly got the term vector from mis-matched global/leaf doc ID, this test may fail
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Document doc = new Document();
        doc.Add(new Field("body", "word aberration", fieldType));
        iw.AddDocument(doc);

        iw.Commit(); // make segment

        doc = new Document();
        doc.Add(new Field("body", "word absolve", fieldType));
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        Query query = new PrefixQuery(new Term("body", "ab"));
        TopDocs topDocs = searcher.Search(query, 10);

        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, topDocs).GetValueOrDefault("body");
        Arrays.Sort(snippets);
        AssertEquals("[word <b>aberration</b>, word <b>absolve</b>]", Arrays.ToString(snippets));

        ir.Dispose();
    }

    public virtual void TestPositionSensitiveWithWildcardDoesNotHighlight()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Document doc = new Document();
        doc.Add(new Field("body", "iterate insect ipswitch illinois indirect", fieldType));
        doc.Add(NewTextField("id", "id", Field.Store.Yes));

        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        int docID = searcher.Search(new TermQuery(new Term("id", "id")), 1).ScoreDocs[0].Doc;

        PhraseQuery pq = new PhraseQuery.Builder().Add(new Term("body", "consent")).Add(new Term("body", "order")).Build();

        BooleanQuery query = new BooleanQuery.Builder().Add(new WildcardQuery(new Term("body", "enforc*")), Occur.Must).Add(pq, Occur.Must).Build();

        int[] docIds = new int[] { docID };

        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIds, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals("iterate insect ipswitch illinois indirect", snippets[0]);
        ir.Dispose();
    }

    public virtual void TestCustomSpanQueryHighlighting()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Document doc = new Document();
        doc.Add(new Field("body", "alpha bravo charlie delta echo foxtrot golf hotel india juliet", fieldType));
        doc.Add(NewTextField("id", "id", Field.Store.Yes));

        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();

        int docId = searcher.Search(new TermQuery(new Term("id", "id")), 1).ScoreDocs[0].Doc;

        WildcardQuery wildcardQuery = new WildcardQuery(new Term("body", "foxtr*"));
        SpanMultiTermQueryWrapper<WildcardQuery> wildcardQueryWrapper = new SpanMultiTermQueryWrapper<WildcardQuery>(wildcardQuery);

        SpanQuery wrappedQuery = new MyWrapperSpanQuery(wildcardQueryWrapper);

        BooleanQuery query = new BooleanQuery.Builder().Add(wrappedQuery, Occur.Should).Build();

        int[] docIds = new int[] { docId };

        string[] snippets = highlighter.HighlightFields(new string[] { "body" }, query, docIds, new int[] { 2 }).GetValueOrDefault("body");
        AssertEquals(1, snippets.Length);
        AssertEquals("alpha bravo charlie delta echo <b>foxtrot</b> golf hotel india juliet", snippets[0]);
        ir.Dispose();
    }

    private class MyWrapperSpanQuery : SpanQuery
    {
        private readonly SpanQuery originalQuery;

        internal MyWrapperSpanQuery(SpanQuery originalQuery)
        {
            this.originalQuery = Objects.RequireNonNull(originalQuery);
        }

        public override string Field => originalQuery.Field;

        public override string ToString(string field)
        {
            return "(Wrapper[" + originalQuery.ToString(field) + "])";
        }

        public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return originalQuery.CreateWeight(searcher, scoreMode, boost);
        }

        public override void Visit(QueryVisitor visitor)
        {
            originalQuery.Visit(visitor.GetSubVisitor(Occur.Must, this));
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query newOriginalQuery = originalQuery.Rewrite(indexSearcher);
            if (newOriginalQuery != originalQuery)
            {
                return new MyWrapperSpanQuery((SpanQuery)newOriginalQuery);
            }

            return this;
        }

        public override bool Equals(Query o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            return originalQuery.Equals(((MyWrapperSpanQuery)o).originalQuery);
        }

        public override int GetHashCode()
        {
            return originalQuery.GetHashCode();
        }
    }

    // LUCENE-7717 bug, ordering of MTQ AutomatonQuery detection
    public virtual void TestRussianPrefixQuery()
    {
        Analyzer analyzer = new StandardAnalyzer();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, analyzer);
        string field = "title";
        Document doc = new Document();
        doc.Add(new Field(field, "я", fieldType)); // Russian char; uses 2 UTF8 bytes
        iw.AddDocument(doc);
        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        Query query = new PrefixQuery(new Term(field, "я"));
        TopDocs topDocs = searcher.Search(query, 1);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, analyzer);
        string[] snippets = highlighter.Highlight(field, query, topDocs);
        AssertEquals("[<b>я</b>]", Arrays.ToString(snippets));
        ir.Dispose();
    }

    // LUCENE-7719
    public virtual void TestMultiByteMTQ()
    {
        Analyzer analyzer = new KeywordAnalyzer();
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, analyzer))
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                iw.DeleteAll();
                string field = "title";
                string value = RandomStrings.RandomUnicodeOfLength(Random(), 3);
                if (value.Contains(UnifiedHighlighter.MultivalSepChar + ""))
                { // will throw things off
                    continue;
                }

                int[] valuePoints = value.CodePoints().ToArray();

                iw.AddDocument(Collections.Singleton(new Field(field, value, fieldType)));
                iw.Commit();
                using (IndexReader ir = iw.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(ir);
                    UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, analyzer).WithBreakIterator(() => new WholeBreakIterator());
                    UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);

                    // Test PrefixQuery
                    Query query = new PrefixQuery(new Term(field, UnicodeUtil.NewString(valuePoints, 0, 1)));
                    HighlightAndAssertMatch(searcher, highlighter, query, field, value);

                    // Test TermRangeQuery
                    query = new TermRangeQuery(field, new BytesRef(value), new BytesRef(value), true, true);
                    HighlightAndAssertMatch(searcher, highlighter, query, field, value);

                    // Test FuzzyQuery
                    query = new FuzzyQuery(new Term(field, value + "Z"), 1);
                    HighlightAndAssertMatch(searcher, highlighter, query, field, value);

                    if (valuePoints.Length != 3)
                    {
                        continue; // even though we ask RandomStrings for a String with 3 code points, it seems
                        // sometimes it's less
                    }

                    // Test WildcardQuery
                    query = new WildcardQuery(new Term(field, new StringBuilder().Append(WildcardQuery.WildcardEscape).AppendCodePoint(valuePoints[0]).Append(WildcardQuery.WildcardChar).Append(WildcardQuery.WildcardEscape).AppendCodePoint(valuePoints[2]).ToString()));
                    HighlightAndAssertMatch(searcher, highlighter, query, field, value);

                    // TODO hmmm; how to randomly generate RegexpQuery? Low priority; we've covered the others
                    // well.
                }
            }
        }
    }

    private void HighlightAndAssertMatch(IndexSearcher searcher, UnifiedHighlighter highlighter, Query query, string field, string fieldVal)
    {
        TopDocs topDocs = searcher.Search(query, 1);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight(field, query, topDocs);
        AssertEquals("[<b>" + fieldVal + "</b>]", Arrays.ToString(snippets));
    }
}

public class TestUnifiedHighlighterMTQPostings : TestUnifiedHighlighterMTQ
{
    public TestUnifiedHighlighterMTQPostings() : base(postingsType)
    {
    }
}

public class TestUnifiedHighlighterMTQTermVectors : TestUnifiedHighlighterMTQ
{
    public TestUnifiedHighlighterMTQTermVectors() : base(tvType)
    {
    }
}

public class TestUnifiedHighlighterMTQPostingsWithTV : TestUnifiedHighlighterMTQ
{
    public TestUnifiedHighlighterMTQPostingsWithTV() : base(postingsWithTvType)
    {
    }
}

public class TestUnifiedHighlighterMTQAnalysis : TestUnifiedHighlighterMTQ
{
    public TestUnifiedHighlighterMTQAnalysis() : base(reanalysisType)
    {
    }
}
