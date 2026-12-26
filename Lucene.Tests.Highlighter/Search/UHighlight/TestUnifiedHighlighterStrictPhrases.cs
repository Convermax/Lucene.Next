using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Index;
using Lucene.Util;
using HighlightFlag = Lucene.Search.UHighlight.UnifiedHighlighter.HighlightFlag;

namespace Lucene.Search.UHighlight;

// TODO rename to reflect position sensitivity
public abstract class TestUnifiedHighlighterStrictPhrases : UnifiedHighlighterTestBase
{
    internal RandomIndexWriter indexWriter;
    internal IndexSearcher searcher;
    internal UnifiedHighlighter highlighter;
    internal UnifiedHighlighter.Builder uhBuilder;
    internal IndexReader indexReader;

    // Is it okay if a match (identified by offset pair) appears multiple times in the passage?
    internal AtomicBoolean dupMatchAllowed = new AtomicBoolean(true);

    public TestUnifiedHighlighterStrictPhrases(FieldType fieldType) : base(fieldType)
    {
    }

    public override void SetUp()
    {
        base.SetUp();
        indexAnalyzer.SetPositionIncrementGap(3); // more than default
        indexWriter = NewIndexOrderPreservingWriter();
    }

    public override void TearDown()
    {
        IOUtils.Dispose(indexReader, indexWriter);
        base.TearDown();
    }

    private Document NewDoc(params string[] bodyVals)
    {
        Document doc = new Document();
        foreach (string bodyVal in bodyVals)
        {
            doc.Add(new Field("body", bodyVal, fieldType));
        }

        return doc;
    }

    private void InitReaderSearcherHighlighter()
    {
        indexReader = indexWriter.GetReader();
        searcher = NewSearcher(indexReader);
        uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        highlighter = TestUnifiedHighlighter.RandomUnifiedHighlighter(uhBuilder, EnumSet<HighlightFlag>.Of(HighlightFlag.Phrases, HighlightFlag.MultiTermQuery), true);
        // intercept the formatter in order to check constraints on the passage.
        PassageFormatter defaultFormatter = highlighter.GetFormatter(null);
        highlighter = uhBuilder.WithFormatter(new AnonymousPassageFormatter(this, defaultFormatter)).Build();
    }

    private sealed class AnonymousPassageFormatter(TestUnifiedHighlighterStrictPhrases pclass, PassageFormatter defaultFormatter) : PassageFormatter
    {
        public override object Format(Passage[] passages, string content)
        {
            bool thisDupMatchAllowed = pclass.dupMatchAllowed.GetAndSet(true);
            foreach (Passage passage in passages)
            {
                string prevPair = "";
                for (int i = 0; i < passage.NumMatches; i++)
                {
                    // pad each to make comparable
                    string pair = string.Format(Locale.Root, "{0:D3}-{1:D3}", passage.MatchStarts[i], passage.MatchEnds[i]);
                    int cmp = prevPair.CompareTo(pair);
                    if (cmp == 0)
                    {
                        AssertTrue("dup match in passage at offset " + pair, thisDupMatchAllowed);
                    }
                    else if (cmp > 0)
                    {
                        Fail("bad match order in passage at offset " + pair);
                    }

                    prevPair = pair;
                }
            }

            return defaultFormatter.Format(passages, content);
        }
    }

    private PhraseQuery NewPhraseQuery(string field, string phrase)
    {
        return (PhraseQuery)new QueryBuilder(indexAnalyzer).CreatePhraseQuery(field, phrase);
    }

    private PhraseQuery SetSlop(PhraseQuery query, int slop)
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        Term[] terms = query.Terms;
        int[] positions = query.Positions;
        for (int i = 0; i < terms.Length; i++)
        {
            builder.Add(terms[i], positions[i]);
        }

        builder.SetSlop(slop);
        return builder.Build();
    }

    public virtual void TestBasics()
    {
        indexWriter.AddDocument(NewDoc("Yin yang, filter")); // filter out. test getTermToSpanLists reader 1-doc filter
        indexWriter.AddDocument(NewDoc("yin alone, Yin yang, yin gap yang"));
        InitReaderSearcherHighlighter();

        // query:  -filter +"yin yang"
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "filter")), Occur.MustNot).Add(NewPhraseQuery("body", "yin yang"), Occur.Must).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "yin alone, <b>Yin yang</b>, yin gap yang" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "yin alone, <b>Yin</b> <b>yang</b>, yin gap yang" }, snippets);
        }
    }

    public virtual void TestWithSameTermQuery()
    {
        indexWriter.AddDocument(NewDoc("Yin yang loooooooooong, yin gap yang yong"));
        InitReaderSearcherHighlighter();

        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "yin")), Occur.Must).Add(new TermQuery(new Term("body", "yang")), Occur.Must).Add(new TermQuery(new Term("body", "loooooooooong")), Occur.Must).Add(NewPhraseQuery("body", "yin\\ yang\\ loooooooooong"), Occur.Must) /* add queries for other fields; we shouldn't highlight these because of that. */ .Add(new TermQuery(new Term("title", "yang")), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        dupMatchAllowed.Set(false); // We don't want duplicates from "Yin" being in TermQuery & PhraseQuery.
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>Yin yang loooooooooong</b>, <b>yin</b> gap <b>yang</b> yong" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>Yin</b> <b>yang</b> <b>loooooooooong</b>, <b>yin</b> gap <b>yang</b> yong" }, snippets);
        }
    }

    public virtual void TestPhraseNotInDoc()
    {
        indexWriter.AddDocument(NewDoc("Whatever yin")); // query matches this; highlight it
        indexWriter.AddDocument(NewDoc("nextdoc yin")); // query does NOT match this, only the SHOULD clause does
        InitReaderSearcherHighlighter();

        BooleanQuery query = new BooleanQuery.Builder() /* MUST: */ .Add(new TermQuery(new Term("body", "whatever")), Occur.Must) /* SHOULD: (yet won't) */ .Add(NewPhraseQuery("body", "nextdoc yin"), Occur.Should).Add(NewPhraseQuery("body", "nonexistent yin"), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        AssertArrayEquals(new string[] { "<b>Whatever</b> yin" }, snippets);
    }

    public virtual void TestSubPhrases()
    {
        indexWriter.AddDocument(NewDoc("alpha bravo charlie - charlie bravo alpha"));
        InitReaderSearcherHighlighter();

        BooleanQuery query = new BooleanQuery.Builder().Add(NewPhraseQuery("body", "alpha bravo charlie"), Occur.Must).Add(NewPhraseQuery("body", "alpha bravo"), Occur.Must).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        dupMatchAllowed.Set(false); // We don't want duplicates from both PhraseQuery
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>alpha bravo charlie</b> - charlie bravo alpha" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> <b>charlie</b> - charlie bravo alpha" }, snippets);
        }
    }

    public virtual void TestSynonyms()
    {
        indexWriter.AddDocument(NewDoc("mother father w mom father w dad"));
        InitReaderSearcherHighlighter();

        MultiPhraseQuery query = new MultiPhraseQuery.Builder().Add(new Term[] { new Term("body", "mom"), new Term("body", "mother") }).Add(new Term[] { new Term("body", "dad"), new Term("body", "father") }).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>mother father</b> w <b>mom father</b> w dad" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>mother</b> <b>father</b> w <b>mom</b> <b>father</b> w dad" }, snippets);
        }
    }

    /// <summary>
    /// Test it does *not* highlight the same term's not next to the span-near. "charlie" in this case.
    /// This particular example exercises "Rewrite" plus "MTQ" in the same query.
    /// </summary>
    public virtual void TestRewriteAndMtq()
    {
        indexWriter.AddDocument(NewDoc("alpha bravo charlie - charlie bravo alpha"));
        InitReaderSearcherHighlighter();

        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("body", "bravo")), new SpanMultiTermQueryWrapper<PrefixQuery>(new PrefixQuery(new Term("body", "ch"))) }, /* REWRITES */ 0, true);

        BooleanQuery query = new BooleanQuery.Builder().Add(snq, Occur.Must).Add(new PrefixQuery(new Term("body", "al")), Occur.Must) /* MTQ */ .Add(NewPhraseQuery("body", "alpha bravo"), Occur.Must) /* add queries for other fields; we shouldn't highlight these because of that. */ .Add(NewPhraseQuery("title", "bravo alpha"), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>alpha bravo</b> <b>charlie</b> - charlie bravo <b>alpha</b>" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> <b>charlie</b> - charlie bravo <b>alpha</b>" }, snippets);
        }

        // do again, this time with MTQ disabled.  We should only find "alpha bravo".
        highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHandleMultiTermQuery(false) /* disable but leave phrase processing enabled */ .Build();

        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        snippets = highlighter.Highlight("body", query, topDocs);

        AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> charlie - charlie bravo alpha" }, snippets);
    }

    /// <summary>
    /// Like <see cref="TestRewriteAndMtq"/> but no freestanding MTQ
    /// </summary>
    public virtual void TestRewrite()
    {
        indexWriter.AddDocument(NewDoc("alpha bravo charlie - charlie bravo alpha"));
        InitReaderSearcherHighlighter();

        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("body", "bravo")), new SpanMultiTermQueryWrapper<PrefixQuery>(new PrefixQuery(new Term("body", "ch"))) }, /* REWRITES */ 0, true);
        BooleanQuery query = new BooleanQuery.Builder().Add(snq, Occur.Must) /* .add(new PrefixQuery(new Term("body", "al")), BooleanClause.Occur.MUST) // */  /* MTQ */ .Add(NewPhraseQuery("body", "alpha bravo"), Occur.Must) /* add queries for other fields; we shouldn't highlight these because of that. */ .Add(NewPhraseQuery("title", "bravo alpha"), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>alpha bravo</b> <b>charlie</b> - charlie bravo alpha" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> <b>charlie</b> - charlie bravo alpha" }, snippets);
        }

        // do again, this time with MTQ disabled.  We should only find "alpha bravo".
        highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHandleMultiTermQuery(false) /* disable but leave phrase processing enabled */ .Build();

        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        snippets = highlighter.Highlight("body", query, topDocs);

        AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> charlie - charlie bravo alpha" }, snippets);
    }

    /// <summary>
    /// Like <see cref="TestRewriteAndMtq"/> but no rewrite.
    /// </summary>
    public virtual void TestMtq()
    {
        indexWriter.AddDocument(NewDoc("alpha bravo charlie - charlie bravo alpha"));
        InitReaderSearcherHighlighter();

        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("body", "bravo")), new SpanTermQuery(new Term("body", "charlie")) }, /* does NOT rewrite */ 0, true);

        BooleanQuery query = new BooleanQuery.Builder().Add(snq, Occur.Must).Add(new PrefixQuery(new Term("body", "al")), Occur.Must) /* MTQ */ .Add(NewPhraseQuery("body", "alpha bravo"), Occur.Must) /* add queries for other fields; we shouldn't highlight these because of that. */ .Add(NewPhraseQuery("title", "bravo alpha"), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>alpha bravo</b> <b>charlie</b> - charlie bravo <b>alpha</b>" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> <b>charlie</b> - charlie bravo <b>alpha</b>" }, snippets);
        }

        // do again, this time with MTQ disabled.
        highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHandleMultiTermQuery(false) /* disable but leave phrase processing enabled */ .Build();

        topDocs = searcher.Search(query, 10, Sort.Indexorder);
        snippets = highlighter.Highlight("body", query, topDocs);

        // note: without MTQ, the WEIGHT_MATCHES is disabled which affects the snippet boundaries
        AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> <b>charlie</b> - charlie bravo alpha" }, snippets);
    }

    public virtual void TestMultiValued()
    {
        indexWriter.AddDocument(NewDoc("one bravo three", "four bravo six"));
        InitReaderSearcherHighlighter();

        BooleanQuery query = new BooleanQuery.Builder().Add(NewPhraseQuery("body", "one bravo"), Occur.Must).Add(NewPhraseQuery("body", "four bravo"), Occur.Must).Add(new PrefixQuery(new Term("body", "br")), Occur.Must).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 2);

        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertArrayEquals(new string[] { "<b>one bravo</b> three... <b>four bravo</b> six" }, snippets);
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>one</b> <b>bravo</b> three... <b>four</b> <b>bravo</b> six" }, snippets);
        }

        // now test phraseQuery won't span across values
        if (Asserts.Enabled && !(indexAnalyzer.GetPositionIncrementGap("body") > 0))
            throw new InvalidOperationException("indexAnalyzer.GetPositionIncrementGap(\"body\")>0");

        PhraseQuery phraseQuery = NewPhraseQuery("body", "three four");
        // 1 too little; won't span
        phraseQuery = SetSlop(phraseQuery, indexAnalyzer.GetPositionIncrementGap("body") - 1);

        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "bravo")), Occur.Must).Add(phraseQuery, Occur.Should).Build();

        topDocs = searcher.Search(query, 10);
        snippets = highlighter.Highlight("body", query, topDocs, 2);
        AssertEquals("one <b>bravo</b> three... four <b>bravo</b> six", snippets[0]);

        // and add just enough slop to cross the values:
        phraseQuery = NewPhraseQuery("body", "three four");
        phraseQuery = SetSlop(phraseQuery, indexAnalyzer.GetPositionIncrementGap("body")); // just enough to span
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "bravo")), Occur.Must).Add(phraseQuery, Occur.Must) /* must match and it will */ .Build();
        topDocs = searcher.Search(query, 10);
        AssertEquals(1, topDocs.TotalHits.Value);
        snippets = highlighter.Highlight("body", query, topDocs, 2);
        if (highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches))
        {
            AssertEquals("one <b>bravo</b> <b>three</b>... four <b>bravo</b> six", snippets[0]);
        }
        else
        {
            AssertEquals("one <b>bravo</b> <b>three</b>... <b>four</b> <b>bravo</b> six", snippets[0]);
        }
    }

    public virtual void TestMaxLen()
    {
        indexWriter.AddDocument(NewDoc("alpha bravo charlie - gap alpha bravo")); // hyphen is at char 21
        InitReaderSearcherHighlighter();
        highlighter = uhBuilder.WithMaxLength(21).Build();

        BooleanQuery query = new BooleanQuery.Builder().Add(NewPhraseQuery("body", "alpha bravo"), Occur.Should).Add(NewPhraseQuery("body", "gap alpha"), Occur.Should).Add(NewPhraseQuery("body", "charlie gap"), Occur.Should).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        bool weightMatches = highlighter.GetFlags("body").Contains(HighlightFlag.WeightMatches);
        if (fieldType == reanalysisType || weightMatches)
        {
            if (weightMatches)
            {
                AssertArrayEquals(new string[] { "<b>alpha bravo</b> charlie -" }, snippets);
            }
            else
            {
                AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> charlie -" }, snippets);
            }
        }
        else
        {
            AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> <b>charlie</b> -" }, snippets);
        }
    }

    public virtual void TestFilteredOutSpan()
    {
        indexWriter.AddDocument(NewDoc("freezing cold stuff like stuff freedom of speech"));
        InitReaderSearcherHighlighter();

        WildcardQuery wildcardQuery = new WildcardQuery(new Term("body", "free*"));
        SpanMultiTermQueryWrapper<WildcardQuery> wildcardSpanQuery = new SpanMultiTermQueryWrapper<WildcardQuery>(wildcardQuery);
        SpanTermQuery termQuery = new SpanTermQuery(new Term("body", "speech"));
        SpanQuery spanQuery = new SpanNearQuery(new SpanQuery[] { wildcardSpanQuery, termQuery }, 3, false);

        BooleanQuery query = new BooleanQuery.Builder().Add(spanQuery, Occur.Must).Build();

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);
        // spans' MatchesIterator exposes each underlying term; thus doesn't enclose intermediate "of"
        AssertArrayEquals(new string[] { "freezing cold stuff like stuff <b>freedom</b> of <b>speech</b>" }, snippets);
    }

    public virtual void TestMatchNoDocsQuery()
    {
        highlighter = UnifiedHighlighter.BuilderWithoutSearcher(indexAnalyzer).WithHighlightPhrasesStrictly(true).Build();
        string content = "whatever";
        object o = highlighter.HighlightWithoutSearcher("body", MatchNoDocsQuery.Instance, content, 1);
        AssertEquals(content, o);
    }

    public virtual void TestPreSpanQueryRewrite()
    {
        indexWriter.AddDocument(NewDoc("There is no accord and satisfaction with this - Consideration of the accord is arbitrary."));
        InitReaderSearcherHighlighter();

        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).WithHighlightPhrasesStrictly(true);
        UnifiedHighlighter.Builder builder = new AnonymousBuilder(this, uhBuilder);
        highlighter = builder.Build();

        BooleanQuery.Builder bqBuilder = new BooleanQuery.Builder();
        Query phraseQuery = new BoostQuery(new PhraseQuery("body", "accord", "and", "satisfaction"), 2.0F);
        Query oredTerms = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(2).Add(new TermQuery(new Term("body", "accord")), Occur.Should).Add(new TermQuery(new Term("body", "satisfaction")), Occur.Should).Add(new TermQuery(new Term("body", "consideration")), Occur.Should).Build();
        Query proximityBoostingQuery = new MyQuery(oredTerms);
        Query totalQuery = bqBuilder.Add(phraseQuery, Occur.Should).Add(proximityBoostingQuery, Occur.Should).Build();
        TopDocs topDocs = searcher.Search(totalQuery, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", totalQuery, topDocs);
        AssertArrayEquals(new string[] { "There is no <b>accord</b> <b>and</b> <b>satisfaction</b> with this - <b>Consideration</b> of the <b>accord</b> is arbitrary." }, snippets);
    }

    private sealed class AnonymousBuilder(TestUnifiedHighlighterStrictPhrases pclass, UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter.Builder(pclass.searcher, pclass.indexAnalyzer)
    {
        public override UnifiedHighlighter Build()
        {
            return new AnonymousUnifiedHighlighter(uhBuilder);
        }

        private sealed class AnonymousUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
        {
            protected internal override HashSet<HighlightFlag> GetFlags(string field)
            {
                HashSet<HighlightFlag> flags = base.GetFlags(field);
                flags.Remove(HighlightFlag.WeightMatches); // unsupported
                return flags;
            }

            protected override ICollection<Query> PreSpanQueryRewrite(Query query)
            {
                if (query is MyQuery)
                {
                    return Collections.SingletonList(((MyQuery)query).wrapped);
                }

                return null;
            }
        }
    }

    // Tests that terms collected out of order due to being present in multiple Spans are handled
    // correctly
    // See LUCENE-8365
    public virtual void TestReverseOrderSpanCollection()
    {
        // Processing order may depend on various optimizations or other weird factor.
        indexWriter.AddDocument(NewDoc("alpha bravo - alpha charlie"));
        indexWriter.AddDocument(NewDoc("alpha charlie - alpha bravo"));
        InitReaderSearcherHighlighter();

        SpanNearQuery query = new SpanNearQuery(new SpanQuery[] { new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("body", "alpha")), new SpanTermQuery(new Term("body", "bravo")) }, 0, true), new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("body", "alpha")), new SpanTermQuery(new Term("body", "charlie")) }, 0, true) }, 10, false);

        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        string[] snippets = highlighter.Highlight("body", query, topDocs);

        AssertArrayEquals(new string[] { "<b>alpha</b> <b>bravo</b> - <b>alpha</b> <b>charlie</b>", "<b>alpha</b> <b>charlie</b> - <b>alpha</b> <b>bravo</b>" }, snippets);
    }

    private class MyQuery : Query
    {
        internal readonly Query wrapped;

        internal MyQuery(Query wrapped)
        {
            this.wrapped = wrapped;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return wrapped.CreateWeight(searcher, scoreMode, boost);
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query newWrapped = wrapped.Rewrite(indexSearcher);
            if (newWrapped != wrapped)
            {
                return new MyQuery(newWrapped);
            }

            return this;
        }

        public override string ToString(string field)
        {
            return "[[[" + wrapped.ToString(field) + "]]]";
        }

        public override bool Equals(Query obj)
        {
            return obj != null && obj.GetType() == GetType() && wrapped.Equals(((MyQuery)wrapped).wrapped);
        }

        public override int GetHashCode()
        {
            return wrapped.GetHashCode();
        }

        public override void Visit(QueryVisitor visitor)
        {
            wrapped.Visit(visitor);
        }
    }

    // Ported from LUCENE-5455 (fixed in LUCENE-8121).  Also see LUCENE-2287.
    public virtual void TestNestedSpanQueryHighlight()
    {
        // For a long time, the highlighters used to assume all query terms within the SpanQuery were
        // valid at the Spans'
        //   position range.  This would highlight occurrences of terms that were actually not matched
        // by the query.
        //   But now using the SpanCollector API we don't make this kind of mistake.
        string FIELD_NAME = "body";
        string indexedText = "x y z x z x a";
        indexWriter.AddDocument(NewDoc(indexedText));
        InitReaderSearcherHighlighter();
        TopDocs topDocs = new TopDocs(new TotalHits(1, TotalHitsRelation.EqualTo), new ScoreDoc[] { new ScoreDoc(0, 1F) });

        string expected = "<b>x</b> <b>y</b> <b>z</b> x z x <b>a</b>";
        Query q = new SpanNearQuery(new SpanQuery[] { new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD_NAME, "x")), new SpanTermQuery(new Term(FIELD_NAME, "y")), new SpanTermQuery(new Term(FIELD_NAME, "z")) }, 0, true), new SpanTermQuery(new Term(FIELD_NAME, "a")) }, 10, false);
        string observed = highlighter.Highlight(FIELD_NAME, q, topDocs)[0];
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Nested SpanNear query not properly highlighted.", expected, observed);

        expected = "x <b>y</b> <b>z</b> <b>x</b> <b>z</b> x <b>a</b>";
        q = new SpanNearQuery(new SpanQuery[] { new SpanOrQuery(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD_NAME, "x")), new SpanTermQuery(new Term(FIELD_NAME, "z")) }, 0, true), new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD_NAME, "y")), new SpanTermQuery(new Term(FIELD_NAME, "z")) }, 0, true)), new SpanOrQuery(new SpanTermQuery(new Term(FIELD_NAME, "a")), new SpanTermQuery(new Term(FIELD_NAME, "b"))) }, 10, false);
        observed = highlighter.Highlight(FIELD_NAME, q, topDocs)[0];
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Nested SpanNear query within SpanOr not properly highlighted.", expected, observed);

        expected = "x <b>y</b> <b>z</b> <b>x</b> <b>z</b> x <b>a</b>";
        q = new SpanNearQuery(new SpanQuery[] { new SpanNearQuery(new SpanQuery[] { new SpanMultiTermQueryWrapper<WildcardQuery>(new WildcardQuery(new Term(FIELD_NAME, "*"))), new SpanTermQuery(new Term(FIELD_NAME, "z")) }, 0, true), new SpanTermQuery(new Term(FIELD_NAME, "a")) }, 10, false);
        observed = highlighter.Highlight(FIELD_NAME, q, topDocs)[0];
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Nested SpanNear query with wildcard not properly highlighted.", expected, observed);

        expected = "<b>x</b> <b>y</b> z x z x <b>a</b>";
        q = new SpanNearQuery(new SpanQuery[] { new SpanOrQuery(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD_NAME, "x")), new SpanTermQuery(new Term(FIELD_NAME, "y")) }, 0, true), new SpanNearQuery(new SpanQuery[] {  /* No hit span query */ new SpanTermQuery(new Term(FIELD_NAME, "z")), new SpanTermQuery(new Term(FIELD_NAME, "a")) }, 0, true)), new SpanTermQuery(new Term(FIELD_NAME, "a")) }, 10, false);
        observed = highlighter.Highlight(FIELD_NAME, q, topDocs)[0];
        if (Verbose)
            JavaSystem.Out.Println("Expected: \"" + expected + "\n" + "Observed: \"" + observed);
        AssertEquals("Nested SpanNear query within SpanOr not properly highlighted.", expected, observed);
    }
}

public class TestUnifiedHighlighterStrictPhrasesPostings : TestUnifiedHighlighterStrictPhrases
{
    public TestUnifiedHighlighterStrictPhrasesPostings() : base(postingsType)
    {
    }
}

public class TestUnifiedHighlighterStrictPhrasesTermVectors : TestUnifiedHighlighterStrictPhrases
{
    public TestUnifiedHighlighterStrictPhrasesTermVectors() : base(tvType)
    {
    }
}

public class TestUnifiedHighlighterStrictPhrasesPostingsWithTV : TestUnifiedHighlighterStrictPhrases
{
    public TestUnifiedHighlighterStrictPhrasesPostingsWithTV() : base(postingsWithTvType)
    {
    }
}

public class TestUnifiedHighlighterStrictPhrasesAnalysis : TestUnifiedHighlighterStrictPhrases
{
    public TestUnifiedHighlighterStrictPhrasesAnalysis() : base(reanalysisType)
    {
    }
}
