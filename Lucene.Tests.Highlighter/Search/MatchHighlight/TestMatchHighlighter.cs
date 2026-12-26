using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.En;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Synonym;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Intervals;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.Tests.Util;
using Lucene.Util;
using Matchers = Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search.MatchHighlight;

public class TestMatchHighlighter : LuceneTestCase
{
    private static readonly string FldId = "id";
    private static readonly string FldText1 = "text1";
    private static readonly string FldText2 = "text2";

    private FieldType TYPE_TEXT_POSITIONS_OFFSETS;
    private FieldType TYPE_TEXT_POSITIONS;

    private PerFieldAnalyzerWrapper analyzer;

    public override void SetUp()
    {
        base.SetUp();
        TYPE_TEXT_POSITIONS = TextField.TypeStored;

        TYPE_TEXT_POSITIONS_OFFSETS = new FieldType(TextField.TypeStored);
        TYPE_TEXT_POSITIONS_OFFSETS.IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
        TYPE_TEXT_POSITIONS_OFFSETS.Freeze();

        Dictionary<string, Analyzer> fieldAnalyzers = new Dictionary<string, Analyzer>();

        // Create an analyzer with some synonyms, just to showcase them.
        SynonymMap synonymMap = BuildSynonymMap(new string[][] { new string[] { "moon\u0000shine", "firewater" }, new string[] { "firewater", "moon\u0000shine" } });

        // Make a non-empty offset gap so that break iterator doesn't go haywire on multivalues
        // glued together.
        int offsetGap = RandomizedTest.RandomIntBetween(1, 2);
        int positionGap = RandomizedTest.RandomFrom(new int[] { 0, 1, 100 });
        Analyzer synonymsAnalyzer = new AnalyzerWithGaps(offsetGap, positionGap, new AnonymousAnalyzer(synonymMap));

        fieldAnalyzers.Put(FldText1, synonymsAnalyzer);
        fieldAnalyzers.Put(FldText2, synonymsAnalyzer);

        analyzer = new PerFieldAnalyzerWrapper(new MissingAnalyzer(), fieldAnalyzers);
    }

    private sealed class AnonymousAnalyzer(SynonymMap synonymMap) : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new WhitespaceTokenizer();
            TokenStream tokenStream = new SynonymGraphFilter(tokenizer, synonymMap, true);
            return new TokenStreamComponents(tokenizer, tokenStream);
        }
    }

    internal static SynonymMap BuildSynonymMap(string[][] synonyms)
    {
        SynonymMap.Builder builder = new SynonymMap.Builder();
        foreach (string[] pair in synonyms)
        {
            MatcherAssert.AssertThat(pair.Length, Matchers.EqualTo(2));
            builder.Add(new CharsRef(pair[0]), new CharsRef(pair[1]), true);
        }

        return builder.Build();
    }

    public virtual void TestBasicUsage()
    {
        new IndexBuilder(this.ToField).Doc(FldText1, "foo bar baz").Doc(FldText1, "bar foo baz").Doc(fields =>
        {
            fields.Add(FldText1, "Very long content but not matching anything.");
            fields.Add(FldText2, "no foo but bar");
        }).Build(analyzer, reader =>
        {
            Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term(FldText1, "foo")), Occur.Should).Add(new TermQuery(new Term(FldText2, "bar")), Occur.Should).Build();

            // In the most basic scenario, we run a search against a query, retrieve
            // top docs...
            IndexSearcher searcher = new IndexSearcher(reader);
            Sort sortOrder = Sort.Indexorder; // So that results are consistently ordered.
            TopDocs topDocs = searcher.Search(query, 10, sortOrder);

            // ...and would want a fixed set of fields from those documents, some of them
            // possibly highlighted if they matched the query.
            //
            // This configures the highlighter so that the FLD_ID field is always returned
            // verbatim,
            // and FLD_TEXT1 is returned *only if it contained a query match*.
            MatchHighlighter highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.VerbatimValue(FldId)).AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", ">", "<"), FldText1.Equals)).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            // Note document field highlights are a stream over documents in topDocs. In the
            // remaining code we will just
            // collect them on the fly into a preformatted string.
            IEnumerable<MatchHighlighter.DocHighlights> highlights = highlighter.Highlight(topDocs, query);
            AssertHighlights(ToDocList(highlights), " 0. id: 0", "    text1: >foo< bar baz", " 1. id: 1", "    text1: bar >foo< baz", " 2. id: 2");

            // In a more realistic use case, you'd want to show the value of a given field
            // *regardless* of whether it
            // contained a highlight or not -- it is odd that document "id: 2" above doesn't have
            // the 'text1' field
            // shown because that field wasn't part of the query match.
            //
            // Let's say the field is also potentially long; if it contains a match,
            // we would want to display the contextual snippet surrounding that match. If it does
            // not contain any
            // matches, we would want to display its content up to a given number of characters
            // (lead lines).
            //
            // Let's do this by adding an appropriate field highlighter on FLD_TEXT1.
            highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.VerbatimValue(FldId)).AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", ">", "<"), FldText1.Equals)).AppendFieldHighlighter(FieldValueHighlighters.MaxLeadingCharacters(10, "...", new HashSet<string> { FldText1 })).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, query)), " 0. id: 0", "    text1: >foo< bar baz", " 1. id: 1", "    text1: bar >foo< baz", " 2. id: 2", "    text1: Very long...");

            // Field highlighters can apply to multiple fields and be chained for convenience.
            // For example, this defines a combined highlighter over both FLD_TEXT1 and FLD_TEXT2.
            HashSet<string> fields = new HashSet<string> { FldText1, FldText2 };
            MatchHighlighter.IFieldValueHighlighter highlightedOrAbbreviated = FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", ">", "<"), fields.Contains).Or(FieldValueHighlighters.MaxLeadingCharacters(10, "...", fields));

            highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.VerbatimValue(FldId)).AppendFieldHighlighter(highlightedOrAbbreviated).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, query)), " 0. id: 0", "    text1: >foo< bar baz", " 1. id: 1", "    text1: bar >foo< baz", " 2. id: 2", "    text1: Very long...", "    text2: no foo but >bar<");
        });
    }

    public virtual void TestSynonymHighlight()
    {
        // There is nothing special needed to highlight or process complex queries, synonyms, etc.
        // Synonyms defined in the constructor of this class.
        new IndexBuilder(this.ToField).Doc(FldText1, "Where the moon shine falls, firewater flows.").Build(analyzer, reader =>
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            Sort sortOrder = Sort.Indexorder; // So that results are consistently ordered.

            MatchHighlighter highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", ">", "<"), FldText1.Equals)).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            Query query = new TermQuery(new Term(FldText1, "firewater"));
            AssertHighlights(ToDocList(highlighter.Highlight(searcher.Search(query, 10, sortOrder), query)), "0. text1: Where the >moon shine< falls, >firewater< flows.");

            query = new PhraseQuery(FldText1, "moon", "shine");
            AssertHighlights(ToDocList(highlighter.Highlight(searcher.Search(query, 10, sortOrder), query)), "0. text1: Where the >moon shine< falls, >firewater< flows.");
        });
    }

    public virtual void TestAnalyzedTextIntervals()
    {
        SynonymMap synonymMap = BuildSynonymMap(new string[][] { new string[] { "moon\u0000shine", "firewater" }, new string[] { "firewater", "moon\u0000shine" } });

        Analyzer analyzer = new AnonymousAnalyzer1(synonymMap);

        new IndexBuilder(this.ToField).Doc(FldText1, "Where the moon shine falls, firewater flows.").Build(analyzer, reader =>
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            Sort sortOrder = Sort.Indexorder; // So that results are consistently ordered.

            MatchHighlighter highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", ">", "<"), FldText1.Equals)).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            {
                // [moon shine, firewater] are synonyms, tokens are lowercased. Porter stemming on.
                Query query = new IntervalQuery(FldText1, Intervals.AnalyzedText("Firewater Fall", analyzer, FldText1, 0, true));

                AssertHighlights(ToDocList(highlighter.Highlight(searcher.Search(query, 10, sortOrder), query)), "0. text1: Where the >moon shine falls<, firewater flows.");
            }
        });
    }

    private sealed class AnonymousAnalyzer1(SynonymMap synonymMap) : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new StandardTokenizer();
            TokenStream ts = tokenizer;
            ts = new Lucene.Analysis.LowerCaseFilter(ts);
            ts = new SynonymGraphFilter(ts, synonymMap, true);
            ts = new PorterStemFilter(ts);
            return new TokenStreamComponents(tokenizer, ts);
        }
    }

    public virtual void TestStandardQueryParserIntervalFunctions()
    {
        Analyzer analyzer = new AnonymousAnalyzer2();

        // Rerun the same test on fields with offsets and without offsets.
        foreach (string field in ListUtils.Of(FldText1, FldText2))
        {
            string inputDocument = "The quick brown fox jumps over the lazy dog";

            string[][] queryResultPairs = new string[][] { new string[] { "fn:ordered(brown dog)", "0. %s: The quick >brown fox jumps over the lazy dog<" }, new string[] { "fn:within(fn:or(lazy quick) 1 fn:or(dog fox))", "0. %s: The quick brown fox jumps over the >lazy< dog" }, new string[] { "fn:containedBy(fox fn:ordered(brown fox dog))", "0. %s: The quick brown >fox< jumps over the lazy dog" }, new string[] { "fn:atLeast(2 quick fox \"furry dog\")", "0. %s: The >quick brown fox< jumps over the lazy dog" }, new string[] { "fn:maxgaps(0 fn:ordered(fn:or(quick lazy) fn:or(fox dog)))", "0. %s: The quick brown fox jumps over the >lazy dog<" }, new string[] { "fn:maxgaps(1 fn:ordered(fn:or(quick lazy) fn:or(fox dog)))", "0. %s: The >quick brown fox< jumps over the >lazy dog<" }, new string[] { "fn:maxwidth(2 fn:ordered(fn:or(quick lazy) fn:or(fox dog)))", "0. %s: The quick brown fox jumps over the >lazy dog<" }, new string[] { "fn:maxwidth(3 fn:ordered(fn:or(quick lazy) fn:or(fox dog)))", "0. %s: The >quick brown fox< jumps over the >lazy dog<" }, new string[] { "fn:or(quick \"fox\")", "0. %s: The >quick< brown >fox< jumps over the lazy dog" }, new string[] { "fn:or(\"quick fox\")" }, new string[] { "fn:phrase(quick brown fox)", "0. %s: The >quick brown fox< jumps over the lazy dog" }, new string[] { "fn:wildcard(jump*)", "0. %s: The quick brown fox >jumps< over the lazy dog" }, new string[] { "fn:wildcard(br*n)", "0. %s: The quick >brown< fox jumps over the lazy dog" }, new string[] { "fn:fuzzyTerm(fxo)", "0. %s: The quick brown >fox< jumps over the lazy dog" }, new string[] { "fn:or(dog fox)", "0. %s: The quick brown >fox< jumps over the lazy >dog<" }, new string[] { "fn:phrase(fn:ordered(quick fox) jumps)", "0. %s: The >quick brown fox jumps< over the lazy dog" }, new string[] { "fn:ordered(quick jumps dog)", "0. %s: The >quick brown fox jumps over the lazy dog<" }, new string[] { "fn:ordered(quick fn:or(fox dog))", "0. %s: The >quick brown fox< jumps over the lazy dog" }, new string[] { "fn:ordered(quick jumps fn:or(fox dog))", "0. %s: The >quick brown fox jumps over the lazy dog<" }, new string[] { "fn:unordered(dog jumps quick)", "0. %s: The >quick brown fox jumps over the lazy dog<" }, new string[] { "fn:unordered(fn:or(fox dog) quick)", "0. %s: The >quick brown fox< jumps over the lazy dog" }, new string[] { "fn:unordered(fn:phrase(brown fox) fn:phrase(fox jumps))", "0. %s: The quick >brown fox jumps< over the lazy dog" }, new string[] { "fn:ordered(fn:phrase(brown fox) fn:phrase(fox jumps))" }, new string[] { "fn:unorderedNoOverlaps(fn:phrase(brown fox) fn:phrase(fox jumps))" }, new string[] { "fn:before(fn:or(brown lazy) fox)", "0. %s: The quick >brown< fox jumps over the lazy dog" }, new string[] { "fn:before(fn:or(brown lazy) fn:or(dog fox))", "0. %s: The quick >brown< fox jumps over the >lazy< dog" }, new string[] { "fn:after(fn:or(brown lazy) fox)", "0. %s: The quick brown fox jumps over the >lazy< dog" }, new string[] { "fn:after(fn:or(brown lazy) fn:or(dog fox))", "0. %s: The quick brown fox jumps over the >lazy< dog" }, new string[] { "fn:within(fn:or(fox dog) 1 fn:or(quick lazy))", "0. %s: The quick brown fox jumps over the lazy >dog<" }, new string[] { "fn:within(fn:or(fox dog) 2 fn:or(quick lazy))", "0. %s: The quick brown >fox< jumps over the lazy >dog<" }, new string[] { "fn:notWithin(fn:or(fox dog) 1 fn:or(quick lazy))", "0. %s: The quick brown >fox< jumps over the lazy dog" }, new string[] { "fn:containedBy(fn:or(fox dog) fn:ordered(quick lazy))", "0. %s: The quick brown >fox< jumps over the lazy dog" }, new string[] { "fn:notContainedBy(fn:or(fox dog) fn:ordered(quick lazy))", "0. %s: The quick brown fox jumps over the lazy >dog<" }, new string[] { "fn:containing(fn:atLeast(2 quick fox dog) jumps)", "0. %s: The quick brown >fox jumps over the lazy dog<" }, new string[] { "fn:notContaining(fn:ordered(fn:or(the The) fn:or(fox dog)) brown)", "0. %s: The quick brown fox jumps over >the lazy dog<" }, new string[] { "fn:overlapping(fn:phrase(brown fox) fn:phrase(fox jumps))", "0. %s: The quick >brown fox< jumps over the lazy dog" }, new string[] { "fn:overlapping(fn:or(fox dog) fn:extend(lazy 2 2))", "0. %s: The quick brown fox jumps over the lazy >dog<" }, new string[] { "fn:nonOverlapping(fn:phrase(brown fox) fn:phrase(lazy dog))", "0. %s: The quick >brown fox< jumps over the lazy dog" }, new string[] { "fn:nonOverlapping(fn:or(fox dog) fn:extend(lazy 2 2))", "0. %s: The quick brown >fox< jumps over the lazy dog" }, new string[] { "fn:atLeast(2 fn:unordered(furry dog) fn:unordered(brown dog) lazy quick)", "0. %s: The >quick >brown fox jumps over the lazy<<> dog<" }, new string[] { "fn:extend(fox 1 2)", "0. %s: The quick >brown fox jumps over< the lazy dog" }, new string[] { "fn:extend(fn:or(dog fox) 2 0)", "0. %s: The >quick brown fox< jumps over >the lazy dog<" }, new string[] { "fn:containedBy(fn:or(fox dog) fn:extend(lazy 3 3))", "0. %s: The quick brown fox jumps over the lazy >dog<" }, new string[] { "fn:notContainedBy(fn:or(fox dog) fn:extend(lazy 3 3))", "0. %s: The quick brown >fox< jumps over the lazy dog" }, new string[] { "fn:containing(fn:extend(fn:or(lazy brown) 1 1) fn:or(fox dog))", "0. %s: The >quick brown fox< jumps over >the lazy dog<" }, new string[] { "fn:notContaining(fn:extend(fn:or(fox dog) 1 0) fn:or(brown yellow))", "0. %s: The quick brown fox jumps over the >lazy dog<" } };

            // Verify assertions.
            new IndexBuilder(this.ToField) /* Just one document and multiple interval queries to check. */ .Doc(field, inputDocument).Build(analyzer, reader =>
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Sort sortOrder = Sort.Indexorder; // So that results are consistently ordered.

                MatchHighlighter highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", ">", "<"), _ => true)).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

                StandardQueryParser qp = new StandardQueryParser(analyzer);

                // Run all pairs of query-expected highlight.
                IList<string> errors = new List<string>();
                foreach (var queryHighlightPair in queryResultPairs)
                {
                    if (Asserts.Enabled && !(queryHighlightPair.Length >= 1))
                        throw new InvalidOperationException("queryHighlightPair.Length>=1");
                    string queryString = queryHighlightPair[0];
                    var query = qp.Parse(queryString, field);
                    var expected = queryHighlightPair.Skip(1).Select(v => string.Format(Locale.Root, v.Replace("%s", "{0}"), field)).ToArray();

                    try
                    {
                        AssertHighlights(ToDocList(highlighter.Highlight(searcher.Search(query, 10, sortOrder), query)), expected);
                    }
                    catch (InvalidOperationException e)
                    {
                        errors.Add("MISMATCH: query: " + queryString + "\n" + e.Message);
                    }
                }

                if (errors.Count > 0)
                {
                    throw new InvalidOperationException(string.Join("\n\n", errors));
                }
            });
        }
    }

    private sealed class AnonymousAnalyzer2() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new StandardTokenizer();
            TokenStream ts = tokenizer;
            ts = new Lucene.Analysis.LowerCaseFilter(ts);
            return new TokenStreamComponents(tokenizer, ts);
        }
    }

    public virtual void TestCustomFieldHighlightHandling()
    {
        // Match highlighter is a showcase of individual components in this package, suitable
        // to create any kind of field-display designs.
        //
        // In this example we will build a custom field highlighting handler that
        // highlights matches over a multivalued field, shows that field's values if it received
        // no matches and limits the number of values displayed to at most 2 (with an appropriate
        // message).
        new IndexBuilder(this.ToField) /* Just one document, one field, four values. */ .Doc(FldText1, "foo bar", "bar foo baz", "bar baz foo", "baz baz baz").Build(analyzer, reader =>
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            Sort sortOrder = Sort.Indexorder;

            // Let's start with the simple predefined highlighter so that the field's value shows
            // and is highlighted when it was part of the hit.
            MatchHighlighter.IFieldValueHighlighter highlighted = FieldValueHighlighters.Highlighted(80 * 3, 2, new PassageFormatter("...", ">", "<"), FldText1.Equals);
            MatchHighlighter highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(highlighted).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            Query query = new TermQuery(new Term(FldText1, "foo"));
            TopDocs topDocs = searcher.Search(query, 10, sortOrder);

            // Note the highlighter is configured with at most 2 snippets so the match on the
            // third value ("bar baz foo") is omitted. Ellipsis isn't inserted too because
            // values are displayed in full.
            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, query)), "0. text1: >foo< bar, bar >foo< baz");

            // So the above works fine if the field received a match but omits it otherwise. We
            // can
            // force the display of this field by chaining with verbatim value highlighter:
            highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(highlighted.Or(FieldValueHighlighters.VerbatimValue(FldText1))).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, MatchAllDocsQuery.Instance)), "0. text1: foo bar, bar foo baz, bar baz foo, baz baz baz");

            // But this is not exactly what we'd like because we want to limit the display of
            // We can now chain it as usual and contemplate the result.
            highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(highlighted.Or(new AtMostNValuesHighlighter(FldText1, 2))).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, query)), "0. text1: >foo< bar, bar >foo< baz");
            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, MatchAllDocsQuery.Instance)), "0. text1: foo bar, bar foo baz, [2 omitted]");
        });
    }

    private sealed class AtMostNValuesHighlighter : MatchHighlighter.IFieldValueHighlighter
    {
        private readonly string field;
        private readonly int limit;

        internal AtMostNValuesHighlighter(string field, int limit)
        {
            this.field = field;
            this.limit = limit;
        }

        public bool IsApplicable(string field, bool hasMatches)
        {
            return Objects.Equals(field, this.field);
        }

        public IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets)
        {
            if (values.Count <= limit)
            {
                return values;
            }
            else
            {
                IList<string> collected = values.SubList(0, limit).ToList();
                int remaining = values.Count - collected.Count;
                collected.Add(string.Format(Locale.Root, "[{0} omitted]", remaining));
                return collected;
            }
        }

        public ICollection<string> AlwaysFetchedFields()
        {
            return Collections.Singleton(field);
        }
    }

    public virtual void TestHighlightMoreQueriesAtOnceShowoff()
    {
        // Match highlighter underlying components are powerful enough to build interesting,
        // if not always super-practical, things. In this case, we would like to highlight
        // a set of matches of *more than one* query over the same set of input documents. This includes
        // highest-scoring passage resolution (from multiple hits) and different highlight markers
        // for each query.
        new IndexBuilder(this.ToField).Doc(FldText1, "foo bar baz").Doc(FldText1, "foo baz bar").Build(analyzer, reader =>
        {
            // Let's start with the two queries. The first one will be an unordered
            // query for (foo, baz) with a max gap of 1; let's use intervals for this.
            Query q1 = new IntervalQuery(FldText1, Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("baz"))));

            // The second one will be a simpler term query for "bar".
            Query q2 = new TermQuery(new Term(FldText1, "bar"));

            // Let's fetch matching documents by combining the two into a Boolean query.
            Query query = new BooleanQuery.Builder().Add(q1, Occur.Should).Add(q2, Occur.Should).Build();

            IndexSearcher searcher = new IndexSearcher(reader);
            Sort sortOrder = Sort.Indexorder; // So that results are consistently ordered.
            TopDocs topDocs = searcher.Search(query, 10, sortOrder);

            // If we use the "regular" highlighter, the result will be slightly odd: a nested
            // highlight over "bar" within the first match. Also, you can't distinguish which of
            // the sub-queries
            // caused which highlight marker... but if it were HTML then you could give the span
            // some semi-translucent background and layered matches would be visible.
            MatchHighlighter highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(FieldValueHighlighters.Highlighted(80 * 3, 1, new PassageFormatter("...", "<span>", "</span>"), FldText1.Equals)).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, query)), "0. text1: <span>foo <span>bar</span> baz</span>", "1. text1: <span>foo baz</span> <span>bar</span>");

            // And this is pretty much it. We now set up query classes to display, set up the
            // highlighter...
            Dictionary<Query, string> queryClassMap = new Dictionary<Query, string> { { q1, "q1" }, { q2, "q2" } };
            highlighter = new MatchHighlighter(searcher, analyzer).AppendFieldHighlighter(new SeparateMarkerFieldHighlighter(FldText1, queryClassMap)).AppendFieldHighlighter(FieldValueHighlighters.SkipRemaining());

            // ...and run highlighting. Note the query passed to the highlighter are individual
            // sub-clauses
            // of the Boolean query used to fetch documents.
            AssertHighlights(ToDocList(highlighter.Highlight(topDocs, q1, q2)), "0. text1: <span class='q1'>foo <span class='q2'>bar</span> baz</span>", "1. text1: <span class='q1'>foo baz</span> <span class='q2'>bar</span>");
        });
    }

    private sealed class SeparateMarkerFieldHighlighter : MatchHighlighter.IFieldValueHighlighter
    {
        private readonly string field;
        private readonly Dictionary<Query, string> queryClassMap;

        internal SeparateMarkerFieldHighlighter(string field, Dictionary<Query, string> queryClassMap)
        {
            this.field = field;
            this.queryClassMap = queryClassMap;
        }

        public bool IsApplicable(string field, bool hasMatches)
        {
            return Objects.Equals(field, this.field) && hasMatches;
        }

        public IList<string> Format(string field, IList<string> values, string contiguousValue, IList<OffsetRange> valueRanges, IList<MatchHighlighter.QueryOffsetRange> matchOffsets)
        {
            PassageSelector passageSelector = new PassageSelector();
            int maxPassageWindow = 80;
            int maxPassages = 3;
            IList<Passage> bestPassages = passageSelector.PickBest(contiguousValue, matchOffsets.Cast<OffsetRange>().ToList(), maxPassageWindow, maxPassages, valueRanges);

            // We know the offset ranges passed to us by MatchHighlighter are instances of
            // QueryOffsetRange
            // so we compute the class based on that.
            Func<OffsetRange, string> queryToClass = range => queryClassMap.GetValueOrDefault(((MatchHighlighter.QueryOffsetRange)range).Query);

            PassageFormatter passageFormatter = new PassageFormatter("...", range => "<span class='" + queryToClass(range) + "'>", _ => "</span>");

            return passageFormatter.Format(contiguousValue, bestPassages, valueRanges);
        }
    }

    private void AssertHighlights(IList<IList<string>> docList, params string[] expectedFormattedLines)
    {
        List<string> actualLines = new List<string>();
        for (int doc = 0; doc < docList.Count; doc++)
        {
            IList<string> fields = docList[doc];
            for (int i = 0; i < fields.Count; i++)
            {
                actualLines.Add((i == 0 ? string.Format(Locale.Root, "{0,2}. ", doc) : "    ") + fields[i]);
            }
        }

        var expectedTrimmed = expectedFormattedLines.Select(s => s.Trim()).ToList();
        var actualTrimmed = actualLines.Select(s => s.Trim()).ToList();
        if (!Objects.Equals(expectedTrimmed, actualTrimmed))
        {
            throw new InvalidOperationException("Actual hits were:\n" + string.Join("\n", actualTrimmed) + "\n\nbut expected them to be:\n" + string.Join("\n", expectedTrimmed));
        }
    }

    private IList<IList<string>> ToDocList(IEnumerable<MatchHighlighter.DocHighlights> highlights)
    {
        return highlights.Select(docHighlights => (IList<string>)docHighlights.Fields.Select(e => e.Key + ": " + string.Join(", ", e.Value)).ToList()).ToList();
    }

    private IIndexableField ToField(string name, string value)
    {
        if (name == FldText1)
        {
            return new Field(name, value, TYPE_TEXT_POSITIONS_OFFSETS);
        }
        else if (name == FldText2)
        {
            return new Field(name, value, TYPE_TEXT_POSITIONS);
        }
        else
        {
            throw new InvalidOperationException("Don't know how to handle this field: " + name);
        }
    }
}
