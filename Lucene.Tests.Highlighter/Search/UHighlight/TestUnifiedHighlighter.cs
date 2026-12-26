using System.Globalization;
using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.En;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Util;
using Lucene.Util.Automaton;
using HighlightFlag = Lucene.Search.UHighlight.UnifiedHighlighter.HighlightFlag;

namespace Lucene.Search.UHighlight;

public abstract class TestUnifiedHighlighter : UnifiedHighlighterTestBase
{
    public TestUnifiedHighlighter(FieldType fieldType) : base(fieldType)
    {
    }

    internal static HashSet<HighlightFlag> GenerateRandomHighlightFlags(EnumSet<HighlightFlag> requiredFlags)
    {
        EnumSet<HighlightFlag> result = new EnumSet<HighlightFlag>(requiredFlags);
        int r = Random().NextInt();
        foreach (HighlightFlag highlightFlag in Enum.GetValues<HighlightFlag>())
        {
            if (((1 << highlightFlag.Ordinal()) & r) == 0)
            {
                result.Add(highlightFlag);
            }
        }

        if (result.Contains(HighlightFlag.WeightMatches))
        {
            // these two are required for WEIGHT_MATCHES
            result.Add(HighlightFlag.MultiTermQuery);
            result.Add(HighlightFlag.Phrases);
        }

        return result;
    }

    /// <summary>
    /// This randomized test method uses builder from the UH class.
    /// </summary>
    internal static UnifiedHighlighter RandomUnifiedHighlighter(IndexSearcher searcher, Analyzer indexAnalyzer)
    {
        return RandomUnifiedHighlighter(searcher, indexAnalyzer, EnumSet<HighlightFlag>.NoneOf(typeof(HighlightFlag)), null);
    }

    internal static UnifiedHighlighter RandomUnifiedHighlighter(IndexSearcher searcher, Analyzer indexAnalyzer, EnumSet<HighlightFlag> mandatoryFlags, bool? requireFieldMatch)
    {
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        return RandomUnifiedHighlighter(uhBuilder, mandatoryFlags, requireFieldMatch);
    }

    internal static UnifiedHighlighter RandomUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder)
    {
        return RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.NoneOf(typeof(HighlightFlag)), null);
    }

    internal static UnifiedHighlighter RandomUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder, EnumSet<HighlightFlag> mandatoryFlags, bool? requireFieldMatch)
    {
        uhBuilder.WithCacheFieldValCharsThreshold(Random().NextInt(100));
        if (requireFieldMatch == false || (requireFieldMatch == null && Random().NextBoolean()))
        {
            uhBuilder.WithFieldMatcher(_ => true); // requireFieldMatch==false
        }

        return OverriddenBuilderForTests(uhBuilder, mandatoryFlags).Build();
    }

    internal static UnifiedHighlighter OverrideFieldMatcherForTests(UnifiedHighlighter original, Predicate<string> value, string fieldName)
    {
        return UnifiedHighlighter.GetBuilder(original.IndexSearcher, original.IndexAnalyzer).WithFlags(original.GetFlags(fieldName)).WithCacheFieldValCharsThreshold(original.CacheFieldValCharsThreshold).WithFieldMatcher(value).Build();
    }

    internal static UnifiedHighlighter.Builder OverriddenBuilderForTests(UnifiedHighlighter.Builder uhBuilder, EnumSet<HighlightFlag> mandatoryFlags)
    {
        return new AnonymousBuilder(uhBuilder, mandatoryFlags);
    }

    private sealed class AnonymousBuilder(UnifiedHighlighter.Builder uhBuilder, EnumSet<HighlightFlag> mandatoryFlags) : UnifiedHighlighter.Builder(uhBuilder.searcher, uhBuilder.indexAnalyzer)
    {
        internal new HashSet<HighlightFlag> flags;

        public override UnifiedHighlighter Build()
        {
            return new AnonymousUnifiedHighlighter1(this, uhBuilder, mandatoryFlags);
        }

        private sealed class AnonymousUnifiedHighlighter1(AnonymousBuilder pclass, UnifiedHighlighter.Builder uhBuilder, EnumSet<HighlightFlag> mandatoryFlags) : UnifiedHighlighter(uhBuilder)
        {
            protected override HashSet<HighlightFlag> EvaluateFlags(UnifiedHighlighter.Builder builder)
            {
                if (Objects.NonNull(pclass.flags))
                {
                    return pclass.flags;
                }

                return pclass.flags = GenerateRandomHighlightFlags(mandatoryFlags);
            }
        }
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
        Query query = new TermQuery(new Term("body", "highlighting"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(2, snippets.Length);
        AssertEquals("Just a test <b>highlighting</b> from postings. ", snippets[0]);
        AssertEquals("<b>Highlighting</b> the first term. ", snippets[1]);

        ir.Dispose();
    }

    public virtual void TestWithFlagsOverridesBooleanOptions()
    {
        HashSet<HighlightFlag> flags = EnumSet<HighlightFlag>.Of(HighlightFlag.Phrases);
        UnifiedHighlighter highlighter = UnifiedHighlighter.BuilderWithoutSearcher(indexAnalyzer).WithHandleMultiTermQuery(true).WithWeightMatches(true).WithFlags(flags).Build();
        AssertEquals(flags, highlighter.GetFlags("body"));
    }

    public virtual void TestWithFlagsDropsInconsistentWeightMatches()
    {
        // WEIGHT_MATCHES requires MULTI_TERM_QUERY, PHRASES and PASSAGE_RELEVANCY_OVER_SPEED
        UnifiedHighlighter highlighter = UnifiedHighlighter.BuilderWithoutSearcher(indexAnalyzer).WithFlags(EnumSet<HighlightFlag>.Of(HighlightFlag.Phrases, HighlightFlag.WeightMatches)).Build();
        AssertEquals(EnumSet<HighlightFlag>.Of(HighlightFlag.Phrases), highlighter.GetFlags("body"));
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

        Query query = new TermQuery(new Term("body", "test"));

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
        Query query = new TermQuery(new Term("body", "test"));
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
        Query query = new TermQuery(new Term("body", "test"));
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
        Query query = new TermQuery(new Term("body", "field"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 10);
        AssertEquals(1, snippets.Length);
        string highlightedValue = "This is a multivalued <b>field</b>. Sentencetwo <b>field</b>.";
        AssertEquals(highlightedValue + "... " + highlightedValue, snippets[0]);

        ir.Dispose();
    }

    public virtual void TestMultipleFields()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Field title = new Field("title", "", RandomFieldType(Random()));
        Document doc = new Document();
        doc.Add(body);
        doc.Add(title);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        title.SetStringValue("I am hoping for the best.");
        iw.AddDocument(doc);
        body.SetStringValue("Highlighting the first term. Hope it works.");
        title.SetStringValue("But best may not be good enough.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "highlighting")), Occur.Should).Add(new TermQuery(new Term("title", "best")), Occur.Should).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(2, topDocs.TotalHits.Value);
        Dictionary<string, string[]> snippets = highlighter.HighlightFields(new string[] { "body", "title" }, query, topDocs);
        AssertEquals(2, snippets.Count);
        AssertEquals("Just a test <b>highlighting</b> from postings. ", snippets.GetValueOrDefault("body")[0]);
        AssertEquals("<b>Highlighting</b> the first term. ", snippets.GetValueOrDefault("body")[1]);
        AssertEquals("I am hoping for the <b>best</b>.", snippets.GetValueOrDefault("title")[0]);
        AssertEquals("But <b>best</b> may not be good enough.", snippets.GetValueOrDefault("title")[1]);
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
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "highlighting")), Occur.Should).Add(new TermQuery(new Term("body", "just")), Occur.Should).Add(new TermQuery(new Term("body", "first")), Occur.Should).Build();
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
        Query query = new TermQuery(new Term("body", "test"));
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
        PhraseQuery query = new PhraseQuery.Builder().Add(new Term("body", "buddhist")).Add(new Term("body", "origins")).Build();
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHighlightPhrasesStrictly(false);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        if (highlighter.GetFlags("body").ContainsAll(EnumSet<HighlightFlag>.Of(HighlightFlag.WeightMatches, HighlightFlag.Phrases)))
        {
            AssertTrue(snippets[0], snippets[0].Contains("<b>Buddhist origins</b>"));
        }
        else
        {
            AssertTrue(snippets[0], snippets[0].Contains("<b>Buddhist</b> <b>origins</b>"));
        }

        ir.Dispose();
    }

    public virtual void TestHighlighterDefaultFlags()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Document document = new Document();
        document.Add(new Field("body", "test body", fieldType));
        iw.AddDocument(document);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();
        HashSet<HighlightFlag> flags = highlighter.GetFlags("body");
        AssertTrue(flags.Contains(HighlightFlag.Phrases));
        AssertTrue(flags.Contains(HighlightFlag.MultiTermQuery));
        AssertTrue(flags.Contains(HighlightFlag.PassageRelevancyOverSpeed));
        AssertTrue(flags.Contains(HighlightFlag.WeightMatches));
        // if more flags are added, bump the number below and add an assertTrue or assertFalse above
        AssertEquals(4, Enum.GetValues<HighlightFlag>().Length);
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
        PhraseQuery query = new PhraseQuery.Builder().Add(new Term("body", "curious")).Add(new Term("body", "george")).Build();
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHighlightPhrasesStrictly(false);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertFalse(snippets[0].Contains("<b>Curious</b>Curious"));
        ir.Dispose();
    }

    public virtual void TestCambridgeMA()
    {
        using StreamReader r = new StreamReader(typeof(TestUnifiedHighlighter).Assembly.GetManifestResourceStream("Lucene.Search.UHighlight.CambridgeMA.utf8"), Encoding.UTF8);
        string text = r.ReadLine();
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Field body = new Field("body", text, fieldType);
        Document document = new Document();
        document.Add(body);
        iw.AddDocument(document);
        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "porter")), Occur.Should).Add(new TermQuery(new Term("body", "square")), Occur.Should).Add(new TermQuery(new Term("body", "massachusetts")), Occur.Should).Build();
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(int.MaxValue - 1);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertTrue(snippets[0].Contains("<b>Square</b>"));
        AssertTrue(snippets[0].Contains("<b>Porter</b>"));
        ir.Dispose();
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
        Query query = new TermQuery(new Term("body", "test"));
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

        BooleanQuery query2 = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "both")), Occur.MustNot).Build();

        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "terms")), Occur.Should).Add(query2, Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithMaxLength(int.MaxValue - 1);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertFalse(snippets[0].Contains("<b>both</b>"));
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
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithBreakIterator(() => new WholeBreakIterator()).WithMaxLength(10000);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder);
        Query query = new TermQuery(new Term("body", "test"));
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
        Query query = new TermQuery(new Term("body", "highlighting"));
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
        UnifiedHighlighter highlighter = new AnonymousBuilder1(uhBuilder, text, searcher).Build();
        Query query = new TermQuery(new Term("body", "test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals(1, snippets.Length);
        AssertEquals("This is a <b>test</b>.  Just highlighting from postings. This is also a much sillier <b>test</b>.  Feel free to <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b> <b>test</b>.", snippets[0]);

        ir.Dispose();
    }

    private sealed class AnonymousBuilder1(UnifiedHighlighter.Builder uhBuilder, string text, IndexSearcher searcher) : UnifiedHighlighter.Builder(searcher, uhBuilder.indexAnalyzer)
    {
        public override UnifiedHighlighter Build()
        {
            return new AnonymousUnifiedHighlighter(text, uhBuilder);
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
        Query query = new TermQuery(new Term("body", "highlighting"));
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

        Query query = new TermQuery(new Term("body", "highlighting"));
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
        Query query = new TermQuery(new Term("body", "highlighting"));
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
        Query query = new TermQuery(new Term("body", "highlighting"));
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
        Query query = new TermQuery(new Term("bogus", "highlighting"));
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

        Query query = new TermQuery(new Term("body", "highlighting"));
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

        Query query = new TermQuery(new Term("body", "highlighting"));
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
        Query query = new TermQuery(new Term("body", "answer"));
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

    public virtual void TestMultipleSnippetSizes()
    {
        RandomIndexWriter iw = NewIndexOrderPreservingWriter();

        Field body = new Field("body", "", fieldType);
        Field title = new Field("title", "", RandomFieldType(Random()));
        Document doc = new Document();
        doc.Add(body);
        doc.Add(title);

        body.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        title.SetStringValue("This is a test. Just a test highlighting from postings. Feel free to ignore.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer);
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "test")), Occur.Should).Add(new TermQuery(new Term("title", "test")), Occur.Should).Build();
        Dictionary<string, string[]> snippets = highlighter.HighlightFields(new string[] { "title", "body" }, query, new int[] { 0 }, new int[] { 1, 2 });
        string titleHighlight = snippets.GetValueOrDefault("title")[0];
        string bodyHighlight = snippets.GetValueOrDefault("body")[0];
        AssertEquals("This is a <b>test</b>. ", titleHighlight);
        AssertEquals("This is a <b>test</b>. Just a <b>test</b> highlighting from postings. ", bodyHighlight);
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
        Query query = new TermQuery(new Term("body", "highlighting"));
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

        PassageFormatter passageFormatter = new AnonymousPassageFormatter();
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithFormatter(passageFormatter).Build();
        Query query = new TermQuery(new Term("body", "highlighting"));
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

    public virtual void TestFieldMatcherTermQuery()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighterNoFieldMatch = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithFieldMatcher(_ => true).Build();
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighterFieldMatch = OverrideFieldMatcherForTests(RandomUnifiedHighlighter(uhBuilder), null, "text");

        BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder().Add(new TermQuery(new Term("text", "some")), Occur.Should).Add(new TermQuery(new Term("text", "field")), Occur.Should).Add(new TermQuery(new Term("text", "this")), Occur.Should).Add(new TermQuery(new Term("title", "is")), Occur.Should).Add(new TermQuery(new Term("title", "this")), Occur.Should).Add(new TermQuery(new Term("category", "this")), Occur.Should).Add(new TermQuery(new Term("category", "some")), Occur.Should).Add(new TermQuery(new Term("category", "category")), Occur.Should);
        Query query = queryBuilder.Build();

        // title
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the title <b>field</b>.", snippets[0]);

            snippets = highlighterFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the title field.", snippets[0]);

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "text".Equals, "text");
            snippets = highlighterFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> is the title <b>field</b>.", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "text");
        }

        // text
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the text <b>field</b>. You can put <b>some</b> text if you want.", snippets[0]);

            snippets = highlighterFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> is the text <b>field</b>. You can put <b>some</b> text if you want.", snippets[0]);

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "title".Equals, "title");
            snippets = highlighterFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the text field. ", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "title");
        }

        // category
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the <b>category</b> <b>field</b>.", snippets[0]);

            snippets = highlighterFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> is the <b>category</b> field.", snippets[0]);

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "title".Equals, "title");
            snippets = highlighterFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the category field.", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "title");
        }

        ir.Dispose();
    }

    public virtual void TestFieldMatcherMultiTermQuery()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighterNoFieldMatch = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithFieldMatcher(_ => true).Build();
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighterFieldMatch = OverrideFieldMatcherForTests(RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.Of(HighlightFlag.MultiTermQuery), null), null, "text");

        BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder().Add(new FuzzyQuery(new Term("text", "sime"), 1), Occur.Should).Add(new PrefixQuery(new Term("text", "fie")), Occur.Should).Add(new PrefixQuery(new Term("text", "thi")), Occur.Should).Add(new TermQuery(new Term("title", "is")), Occur.Should).Add(new PrefixQuery(new Term("title", "thi")), Occur.Should).Add(new PrefixQuery(new Term("category", "thi")), Occur.Should).Add(new FuzzyQuery(new Term("category", "sime"), 1), Occur.Should).Add(new PrefixQuery(new Term("category", "categ")), Occur.Should);
        Query query = queryBuilder.Build();

        // title
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the title <b>field</b>.", snippets[0]);

            snippets = highlighterFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the title field.", snippets[0]);

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "text".Equals, "text");
            snippets = highlighterFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> is the title <b>field</b>.", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "text");
        }

        // text
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the text <b>field</b>. You can put <b>some</b> text if you want.", snippets[0]);

            snippets = highlighterFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> is the text <b>field</b>. You can put <b>some</b> text if you want.", snippets[0]);

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "title".Equals, "title");
            snippets = highlighterFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the text field. ", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "title");
        }

        // category
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the <b>category</b> <b>field</b>.", snippets[0]);

            snippets = highlighterFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> is the <b>category</b> field.", snippets[0]);

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "title".Equals, "title");
            snippets = highlighterFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("<b>This</b> <b>is</b> the category field.", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "title");
        }

        ir.Dispose();
    }

    public virtual void TestMaskedFields()
    {
        Dictionary<string, Analyzer> fieldAnalyzers = new Dictionary<string, Analyzer>();
        fieldAnalyzers.Put("field", new WhitespaceAnalyzer());
        fieldAnalyzers.Put("field_english", new EnglishAnalyzer()); // English stemming and stopwords
        fieldAnalyzers.Put( /* Each letter is a token */ "field_characters", new MockAnalyzer(Random(), new CharacterRunAutomaton(new RegExp(".").ToAutomaton()), true));
        fieldAnalyzers.Put( /* Every three letters is a token */ "field_triples", new MockAnalyzer(Random(), new CharacterRunAutomaton(new RegExp("...").ToAutomaton()), true));
        Analyzer analyzer = new AnonymousDelegatingAnalyzerWrapper(fieldAnalyzers);
        FieldType fieldTypeMatched = new FieldType(fieldType);
        fieldTypeMatched.IsStored = false; // matched fields don't need to be stored
        fieldTypeMatched.Freeze();

        using (Directory dir = NewDirectory())
        {
            using (IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(analyzer)))
            {
                Document doc = new Document();
                doc.Add(new Field("field", "dance with star", fieldType));
                doc.Add(new Field("field_english", "dance with star", fieldTypeMatched));
                doc.Add(new Field("field_characters", "dance with star", fieldTypeMatched));
                doc.Add(new Field("field_triples", "dance with star", fieldTypeMatched));
                writer.AddDocument(doc);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                // field is highlighted based on the matches from the "field_english"
                MaskedFieldsTestCase(analyzer, searcher, "field", new HashSet<string> { "field_english" }, "dancing with the stars", "<b>dance with star</b>", "<b>dance</b> with <b>star</b>");

                // field is highlighted based on the matches from the "field_characters"
                MaskedFieldsTestCase(analyzer, searcher, "field", new HashSet<string> { "field_characters" }, "danc", "<b>danc</b>e with star", "<b>d</b><b>a</b><b>n</b><b>c</b>e with star");

                // field is highlighted based on the matches from the "field_triples"
                MaskedFieldsTestCase(analyzer, searcher, "field", new HashSet<string> { "field_triples" }, "danc", "<b>dan</b>ce with star", "<b>dan</b>ce with star");

                // field is highlighted based on the matches from the "field_characters" and
                // "field_triples"
                MaskedFieldsTestCase(analyzer, searcher, "field", new HashSet<string> { "field_triples", "field_characters" }, "danc", "<b>danc</b>e with star", "<b>dan</b><b>c</b>e with star");
            }
        }
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper(Dictionary<string, Analyzer> fieldAnalyzers) : DelegatingAnalyzerWrapper(Analyzer.PerFieldReuseStrategy)
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return fieldAnalyzers.GetValueOrDefault(fieldName);
        }
    }

    private static void MaskedFieldsTestCase(Analyzer analyzer, IndexSearcher searcher, string field, HashSet<string> maskedFields, string queryText, string expectedSnippetWithWeightMatches, string expectedSnippetWithoutWeightMatches)
    {
        QueryBuilder queryBuilder = new QueryBuilder(analyzer);
        BooleanQuery.Builder boolQueryBuilder = new BooleanQuery.Builder();
        Query fieldPhraseQuery = queryBuilder.CreatePhraseQuery(field, queryText, 2);
        boolQueryBuilder.Add(fieldPhraseQuery, Occur.Should);
        foreach (string maskedField in maskedFields)
        {
            fieldPhraseQuery = queryBuilder.CreatePhraseQuery(maskedField, queryText, 2);
            boolQueryBuilder.Add(fieldPhraseQuery, Occur.Should);
        }

        Query query = boolQueryBuilder.Build();
        TopDocs topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);

        Func<string, HashSet<string>> maskedFieldsFunc = fieldName => fieldName.Equals(field) ? maskedFields : new HashSet<string>();
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, analyzer).WithMaskedFieldsFunc(maskedFieldsFunc);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.Of(HighlightFlag.Phrases), Random().NextBoolean());
        string[] snippets = highlighter.Highlight(field, query, topDocs, 10);
        string expectedSnippet = highlighter.GetFlags(field).Contains(HighlightFlag.WeightMatches) ? expectedSnippetWithWeightMatches : expectedSnippetWithoutWeightMatches;
        AssertEquals(1, snippets.Length);
        AssertEquals(expectedSnippet, snippets[0]);
    }

    public virtual void TestMatchesSlopBug()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();
        Query query = new PhraseQuery(2, "title", "this", "is", "the", "field");
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("title", query, topDocs, 10);
        AssertEquals(1, snippets.Length);
        if (highlighter.GetFlags("title").Contains(HighlightFlag.WeightMatches))
        {
            AssertEquals("<b>This is the title field</b>.", snippets[0]);
        }
        else
        {
            AssertEquals("<b>This</b> <b>is</b> <b>the</b> title <b>field</b>.", snippets[0]);
        }

        ir.Dispose();
    }

    public virtual void TestFieldMatcherPhraseQuery()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighterNoFieldMatch = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer) /* requireFieldMatch=false */ .WithFieldMatcher(_ => true).Build();
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighterFieldMatch = OverrideFieldMatcherForTests(RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.Of(HighlightFlag.Phrases, HighlightFlag.MultiTermQuery), null), null, "text");

        BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder().Add(new PhraseQuery("title", "this", "is", "the", "title"), Occur.Should).Add(new PhraseQuery(2, "category", "this", "is", "the", "field"), Occur.Should).Add(new PhraseQuery("text", "this", "is"), Occur.Should).Add(new PhraseQuery("category", "this", "is"), Occur.Should).Add(new PhraseQuery(1, "text", "you", "can", "put", "text"), Occur.Should);
        Query query = queryBuilder.Build();

        // title
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterNoFieldMatch.GetFlags("title").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is the title field</b>.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> <b>the</b> <b>title</b> <b>field</b>.", snippets[0]);
            }

            snippets = highlighterFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterFieldMatch.GetFlags("title").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is the title</b> field.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> <b>the</b> <b>title</b> field.", snippets[0]);
            }

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "text".Equals, "text");
            snippets = highlighterFieldMatch.Highlight("title", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterFieldMatch.GetFlags("title").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is</b> the title field.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> the title field.", snippets[0]);
            }

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "text");
        }

        // text
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterNoFieldMatch.GetFlags("text").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is the text field</b>. <b>You can put some text</b> if you want.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> <b>the</b> <b>text</b> <b>field</b>. <b>You</b> <b>can</b> <b>put</b> some <b>text</b> if you want.", snippets[0]);
            }

            snippets = highlighterFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterFieldMatch.GetFlags("text").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is</b> the text field. <b>You can put some text</b> if you want.", snippets[0]);
            }
            else
            {
                // note: odd that the first "text" is highlighted.  Apparently WSTE converts PhraseQuery to
                // a SpanNearQuery with
                //   with inorder=false when non-0 slop.  Probably a bug.
                AssertEquals("<b>This</b> <b>is</b> the <b>text</b> field. <b>You</b> <b>can</b> <b>put</b> some <b>text</b> if you want.", snippets[0]);
            }

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "title".Equals, "title");
            snippets = highlighterFieldMatch.Highlight("text", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            AssertEquals("This is the text field. You can put some text if you want.", snippets[0]);
            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "title");
        }

        // category
        {
            TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
            AssertEquals(1, topDocs.TotalHits.Value);
            string[] snippets = highlighterNoFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterNoFieldMatch.GetFlags("category").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is the category field</b>.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> <b>the</b> category <b>field</b>.", snippets[0]);
            }

            snippets = highlighterFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterFieldMatch.GetFlags("category").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is the category field</b>.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> <b>the</b> category <b>field</b>.", snippets[0]);
            }

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, "text".Equals, "text");
            snippets = highlighterFieldMatch.Highlight("category", query, topDocs, 10);
            AssertEquals(1, snippets.Length);
            if (highlighterFieldMatch.GetFlags("category").Contains(HighlightFlag.WeightMatches))
            {
                AssertEquals("<b>This is</b> the category field.", snippets[0]);
            }
            else
            {
                AssertEquals("<b>This</b> <b>is</b> the category field.", snippets[0]);
            }

            highlighterFieldMatch = OverrideFieldMatcherForTests(highlighterFieldMatch, null, "text");
        }

        ir.Dispose();
    }

    // LUCENE-7909
    public virtual void TestNestedBooleanQueryAccuracy()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer, EnumSet<HighlightFlag>.Of(HighlightFlag.WeightMatches), true);

        // This query contains an inner Boolean of two MUST clauses (== "AND").  Only one of them is
        //  actually in the data, the other is not.  We should highlight neither.  We can highlight the
        // outer
        //  SHOULD clauses though.
        Query query = new BooleanQuery.Builder().Add(new PhraseQuery("title", "title", "field"), Occur.Should).Add(new BooleanQuery.Builder().Add(new TermQuery(new Term("category", "category")), Occur.Must).Add(new TermQuery(new Term("category", "nonexistent")), Occur.Must).Build(), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);

        string[] snippets = highlighter.Highlight("title", query, topDocs);
        AssertArrayEquals(new string[] { "This is the <b>title field</b>." }, snippets);

        // no highlights, not of "category" since "nonexistent" wasn't there
        snippets = highlighter.Highlight("category", query, topDocs);
        AssertArrayEquals(new string[] { "This is the category field." }, snippets);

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
        Query query = new TermQuery(new Term("body", "highlighting"));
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

    public virtual void TestUnknownQueryWithWeightMatches()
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
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer, EnumSet<HighlightFlag>.Of(HighlightFlag.WeightMatches), null);
        Query query = new BooleanQuery.Builder() /* simple term query body:one */ .Add(new TermQuery(new Term(body.Name, "one")), Occur.Must) /* a custom query, a leaf, that which matches body:sentence */  /* Note this isn't even an MTQ.  What matters is that Weight.matches works. */ .Add(new AnonymousQuery(body), Occur.Must).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        AssertEquals(1, snippets.Length);
        AssertEquals("Test a <b>one</b> <b>sentence</b> document.", snippets[0]);

        ir.Dispose();
    }

    private sealed class AnonymousQuery(Field body) : Query
    {
        public override string ToString(string field)
        {
            return "bogus";
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            return this;
        }

        // we don't visit terms, and we don't expose an automata.  Thus this appears as
        // some unknown leaf.
        public override void Visit(QueryVisitor visitor)
        {
            if (visitor.AcceptField(body.Name))
            {
                visitor.VisitLeaf(this);
            }
        }

        public override bool Equals(Query obj)
        {
            return this == obj;
        }

        public override int GetHashCode()
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            // TODO maybe should loop through index terms to show we can see other terms
            return new TermQuery(new Term(body.Name, "sentence")).CreateWeight(searcher, scoreMode, boost);
        }
    }

    public virtual void TestQueryWithLongTerm()
    {
        IndexReader ir = IndexSomeFields();
        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter highlighter = RandomUnifiedHighlighter(searcher, indexAnalyzer, EnumSet<HighlightFlag>.Of(HighlightFlag.WeightMatches), true);

        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("title", "a".Repeat(Automata.MaxStringUnionTermLength))), Occur.Should).Add(new TermQuery(new Term("title", "a".Repeat(Automata.MaxStringUnionTermLength + 1))), Occur.Should).Add(new TermQuery(new Term("title", "title")), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);

        string[] snippets = highlighter.Highlight("title", query, topDocs);
        AssertArrayEquals(new string[] { "This is the <b>title</b> field." }, snippets);

        ir.Dispose();
    }
}

public class TestUnifiedHighlighterPostings : TestUnifiedHighlighter
{
    public TestUnifiedHighlighterPostings() : base(postingsType)
    {
    }
}

public class TestUnifiedHighlighterTermVectors : TestUnifiedHighlighter
{
    public TestUnifiedHighlighterTermVectors() : base(tvType)
    {
    }
}

public class TestUnifiedHighlighterPostingsWithTV : TestUnifiedHighlighter
{
    public TestUnifiedHighlighterPostingsWithTV() : base(postingsWithTvType)
    {
    }
}

public class TestUnifiedHighlighterAnalysis : TestUnifiedHighlighter
{
    public TestUnifiedHighlighterAnalysis() : base(reanalysisType)
    {
    }
}
