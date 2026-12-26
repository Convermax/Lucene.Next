using System.Text;
using System.Text.RegularExpressions;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Synonym;
using Lucene.Analysis.Util;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Intervals;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.Tests.Util;
using static Lucene.Support.MatcherAssert.Matchers;
using Matchers = Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search.MatchHighlight;

public class TestMatchRegionRetriever : LuceneTestCase
{
    private static readonly string FldId = IndexBuilder.FldId;

    private static readonly string FldTextPosOffs1 = "field_text_offs1";
    private static readonly string FldTextPosOffs2 = "field_text_offs2";

    private static readonly string FldTextPosOffs = "field_text_offs";
    private static readonly string FldTextPos = "field_text";

    private static readonly string FldTextSynonymsPosOffs = "field_text_syns_offs";
    private static readonly string FldTextSynonymsPos = "field_text_syns";

    private static readonly string FldTextNopos = "field_text_nopos";

    private static readonly string FldNonExisting = "field_missing";

    private FieldType TYPE_STORED_WITH_OFFSETS;
    private FieldType TYPE_STORED_NO_POSITIONS;

    private Analyzer analyzer;

    private static readonly string Stopword1 = "stopword";

    public override void SetUp()
    {
        base.SetUp();
        TYPE_STORED_WITH_OFFSETS = new FieldType(TextField.TypeStored);
        TYPE_STORED_WITH_OFFSETS.IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
        TYPE_STORED_WITH_OFFSETS.Freeze();

        TYPE_STORED_NO_POSITIONS = new FieldType(TextField.TypeStored);
        TYPE_STORED_NO_POSITIONS.IndexOptions = IndexOptions.DocsAndFreqs;
        TYPE_STORED_NO_POSITIONS.Freeze();
        int offsetGap = RandomizedTest.RandomIntBetween(0, 2);
        int positionGap = RandomizedTest.RandomFrom(new int[] { 0, 1, 100 });
        Analyzer whitespaceAnalyzer = new AnalyzerWithGaps(offsetGap, positionGap, new AnonymousAnalyzer());

        SynonymMap synonymMap = TestMatchHighlighter.BuildSynonymMap(new string[][] { new string[] { "foo\u0000bar", "syn1" }, new string[] { "baz", "syn2\u0000syn3" } });

        Analyzer synonymsAnalyzer = new AnonymousAnalyzer1(synonymMap);

        Dictionary<string, Analyzer> fieldAnalyzers = new Dictionary<string, Analyzer>();
        fieldAnalyzers.Put(FldTextPos, whitespaceAnalyzer);
        fieldAnalyzers.Put(FldTextPosOffs, whitespaceAnalyzer);
        fieldAnalyzers.Put(FldTextPosOffs1, whitespaceAnalyzer);
        fieldAnalyzers.Put(FldTextPosOffs2, whitespaceAnalyzer);
        fieldAnalyzers.Put(FldTextNopos, whitespaceAnalyzer);
        fieldAnalyzers.Put(FldTextSynonymsPosOffs, synonymsAnalyzer);
        fieldAnalyzers.Put(FldTextSynonymsPos, synonymsAnalyzer);

        analyzer = new PerFieldAnalyzerWrapper(new MissingAnalyzer(), fieldAnalyzers);
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new WhitespaceTokenizer(CharTokenizer.DefaultMaxWordLen);
            TokenStream tokenStream;
            tokenStream = new Lucene.Analysis.StopFilter(tokenizer, new CharArraySet(new HashSet<string> { Stopword1 }, true));
            return new TokenStreamComponents(tokenizer, tokenStream);
        }
    }

    private sealed class AnonymousAnalyzer1(SynonymMap synonymMap) : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new WhitespaceTokenizer();
            TokenStream tokenStream = new SynonymGraphFilter(tokenizer, synonymMap, true);
            return new TokenStreamComponents(tokenizer, tokenStream);
        }
    }

    private Query stdQueryParser(string query, string defField)
    {
        try
        {
            StandardQueryParser parser = new StandardQueryParser(analyzer);
            parser.DefaultOperator = StandardQueryConfigHandler.Operator.And;
            return parser.Parse(query, defField);
        }
        catch (QueryNodeException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    public virtual void TestTermQueryWithOffsets()
    {
        CheckTermQuery(FldTextPosOffs);
    }

    public virtual void TestTermQueryWithPositions()
    {
        CheckTermQuery(FldTextPos);
    }

    private void CheckTermQuery(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, "foo bar baz").Doc(field, "bar foo baz").Doc(field, "bar baz foo").Doc(field, "bar bar bar irrelevant").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new TermQuery(new Term(field, "foo"))), ContainsInAnyOrder(Fmt("0: (%s: '>foo< bar baz')", field), Fmt("1: (%s: 'bar >foo< baz')", field), Fmt("2: (%s: 'bar baz >foo<')", field)));
        });
    }

    public virtual void TestBooleanMultifieldQueryWithOffsets()
    {
        CheckBooleanMultifieldQuery(FldTextPosOffs);
    }

    public virtual void TestBooleanMultifieldQueryWithPositions()
    {
        CheckBooleanMultifieldQuery(FldTextPos);
    }

    private void CheckBooleanMultifieldQuery(string field)
    {
        Query query = new BooleanQuery.Builder().Add(new PhraseQuery(1, field, "foo", "baz"), Occur.Should).Add(new TermQuery(new Term(FldNonExisting, "abc")), Occur.Should).Add(new TermQuery(new Term(field, "xyz")), Occur.MustNot).Build();

        new IndexBuilder(this.ToField).Doc(field, "foo bar baz abc").Doc(field, "bar foo baz def").Doc(field, "bar baz foo xyz").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, query), ContainsInAnyOrder(Fmt("0: (%s: '>foo bar baz< abc')", field), Fmt("1: (%s: 'bar >foo baz< def')", field)));
        });
    }

    public virtual void TestVariousQueryTypesWithOffsets()
    {
        CheckVariousQueryTypes(FldTextPosOffs);
    }

    public virtual void TestVariousQueryTypesWithPositions()
    {
        CheckVariousQueryTypes(FldTextPos);
    }

    private void CheckVariousQueryTypes(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, "foo bar baz abc").Doc(field, "bar foo baz def").Doc(field, "bar baz foo xyz").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("foo baz", field)), ContainsInAnyOrder(Fmt("0: (%s: '>foo< bar >baz< abc')", field), Fmt("1: (%s: 'bar >foo< >baz< def')", field), Fmt("2: (%s: 'bar >baz< >foo< xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("foo OR xyz", field)), ContainsInAnyOrder(Fmt("0: (%s: '>foo< bar baz abc')", field), Fmt("1: (%s: 'bar >foo< baz def')", field), Fmt("2: (%s: 'bar baz >foo< >xyz<')", field)));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("bas~2", field)), ContainsInAnyOrder(Fmt("0: (%s: 'foo >bar< >baz< >abc<')", field), Fmt("1: (%s: '>bar< foo >baz< def')", field), Fmt("2: (%s: '>bar< >baz< foo xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("\"foo bar\"", field)), ContainsInAnyOrder((Fmt("0: (%s: '>foo bar< baz abc')", field))));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("\"foo bar\"~3", field)), ContainsInAnyOrder(Fmt("0: (%s: '>foo bar< baz abc')", field), Fmt("1: (%s: '>bar foo< baz def')", field), Fmt("2: (%s: '>bar baz foo< xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("ba*", field)), ContainsInAnyOrder(Fmt("0: (%s: 'foo >bar< >baz< abc')", field), Fmt("1: (%s: '>bar< foo >baz< def')", field), Fmt("2: (%s: '>bar< >baz< foo xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("[bar TO bas]", field)), ContainsInAnyOrder(Fmt("0: (%s: 'foo >bar< baz abc')", field), Fmt("1: (%s: '>bar< foo baz def')", field), Fmt("2: (%s: '>bar< baz foo xyz')", field)));

            // Note how document '2' has 'bar' that isn't highlighted (because this
            // document is excluded in the first clause).
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("([bar TO baz] -xyz) OR baz", field)), ContainsInAnyOrder(Fmt("0: (%s: 'foo >bar< >>baz<< abc')", field), Fmt("1: (%s: '>bar< foo >>baz<< def')", field), Fmt("2: (%s: 'bar >baz< foo xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, MatchAllDocsQuery.Instance), Matchers.HasSize(0));
        });

        new IndexBuilder(this.ToField).Doc(field, "foo baz foo").Doc(field, "bas baz foo").Doc(field, "bar baz foo xyz").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("[bar TO baz] -bar", field)), ContainsInAnyOrder(Fmt("0: (%s: 'foo >baz< foo')", field), Fmt("1: (%s: '>bas< >baz< foo')", field)));
        });
    }

    public virtual void TestIntervalQueryHighlightCrossingMultivalueBoundary()
    {
        string field = FldTextPos;
        new IndexBuilder(this.ToField).Doc(field, "foo", "bar").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("bar")))), ContainsInAnyOrder(Fmt("0: (field_text: '>foo< | >bar<')", field)));
        });
    }

    public virtual void TestIntervalQueries()
    {
        string field = FldTextPosOffs;

        new IndexBuilder(this.ToField).Doc(field, "foo baz foo").Doc(field, "bas baz foo").Doc(field, "bar baz foo xyz").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("bas"), Intervals.Term("baz")))), ContainsInAnyOrder(Fmt("1: (field_text_offs: '>bas baz foo<')", field)));

            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Maxgaps(1, Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("bar"))))), ContainsInAnyOrder(Fmt("2: (field_text_offs: '>bar baz foo< xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Containing(Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("bar")), Intervals.Term("foo")))), ContainsInAnyOrder(Fmt("2: (field_text_offs: '>bar baz foo< xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.ContainedBy(Intervals.Term("foo"), Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("bar"))))), ContainsInAnyOrder(Fmt("2: (field_text_offs: 'bar baz >foo< xyz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Overlapping(Intervals.Term("foo"), Intervals.Unordered(Intervals.Term("foo"), Intervals.Term("bar"))))), ContainsInAnyOrder(Fmt("2: (field_text_offs: 'bar baz >foo< xyz')", field)));
        });
    }

    public virtual void TestDegenerateIntervalsWithPositions()
    {
        TestDegenerateIntervals(FldTextPos);
    }

    public virtual void TestDegenerateIntervalsWithOffsets()
    {
        TestDegenerateIntervals(FldTextPosOffs);
    }

    public virtual void TestDegenerateIntervals(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, Fmt("foo %s bar", Stopword1)).Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Extend(Intervals.Term("bar"), 1, 3))), ContainsInAnyOrder(Fmt("0: (%s: 'foo %s >bar<')", field, Stopword1)));

            MatcherAssert.AssertThat(Highlights(reader, new IntervalQuery(field, Intervals.Extend(Intervals.Term("bar"), 5, 100))), ContainsInAnyOrder(Fmt("0: (%s: '>foo %s bar<')", field, Stopword1)));
        });
    }

    public virtual void TestMultivaluedFieldsWithOffsets()
    {
        CheckMultivaluedFields(FldTextPosOffs);
    }

    public virtual void TestMultivaluedFieldsWithPositions()
    {
        CheckMultivaluedFields(FldTextPos);
    }

    public virtual void CheckMultivaluedFields(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, "foo bar", "baz abc", "bad baz").Doc(field, "bar foo", "baz def").Doc(field, "bar baz", "foo xyz").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser("baz", field)), ContainsInAnyOrder(Fmt("0: (%s: '>baz< abc | bad >baz<')", field), Fmt("1: (%s: '>baz< def')", field), Fmt("2: (%s: 'bar >baz<')", field)));
        });
    }

    public virtual void TestMultiFieldHighlights()
    {
        foreach (string[] fieldPairs in new string[][] { new string[] { FldTextPosOffs1, FldTextPosOffs2 }, new string[] { FldTextPos, FldTextPosOffs2 }, new string[] { FldTextPosOffs1, FldTextPos } })
        {
            string field1 = fieldPairs[0];
            string field2 = fieldPairs[1];

            new IndexBuilder(this.ToField).Doc(fields =>
            {
                fields.Add(field1, "foo bar", "baz abc");
                fields.Add(field2, "foo baz", "loo bar");
            }).Build(analyzer, reader =>
            {
                string ordered = string.Join("", new[] { Fmt("(%s: '>baz< abc')", field1), Fmt("(%s: 'loo >bar<')", field2) }.Order(StringComparer.Ordinal));

                MatcherAssert.AssertThat(Highlights(reader, stdQueryParser(field1 + ":baz" + " OR " + field2 + ":bar", field1)), ContainsInAnyOrder(Fmt("0: %s", ordered)));
            });
        }
    }

    /// <summary>
    /// Rewritten Boolean queries may omit matches from <see cref="Lucene.Search.Occur.Should"/> clauses. Check that this isn't the case.
    /// </summary>
    public virtual void TestNoRewrite()
    {
        string field1 = FldTextPosOffs1;
        string field2 = FldTextPosOffs2;

        new IndexBuilder(this.ToField).Doc(fields =>
        {
            fields.Add(field1, "0100");
            fields.Add(field2, "loo bar");
        }).Doc(fields =>
        {
            fields.Add(field1, "0200");
            fields.Add(field2, "foo bar");
        }).Build(analyzer, reader =>
        {
            string expected = Fmt("0: (%s: '>0100<')(%s: 'loo >bar<')", field1, field2);
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser(Fmt("+%s:01* OR %s:bar", field1, field2), field1)), ContainsInAnyOrder(expected));

            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser(Fmt("+%s:01* AND %s:bar", field1, field2), field1)), ContainsInAnyOrder(expected));
        });
    }

    public virtual void TestNestedQueryHitsWithOffsets()
    {
        CheckNestedQueryHits(FldTextPosOffs);
    }

    public virtual void TestNestedQueryHitsWithPositions()
    {
        CheckNestedQueryHits(FldTextPos);
    }

    public virtual void CheckNestedQueryHits(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, "foo bar baz abc").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new BooleanQuery.Builder().Add(new PhraseQuery(1, field, "foo", "baz"), Occur.Should).Add(new TermQuery(new Term(field, "bar")), Occur.Should).Build()), ContainsInAnyOrder(Fmt("0: (%s: '>foo >bar< baz< abc')", field)));

            MatcherAssert.AssertThat(Highlights(reader, new BooleanQuery.Builder().Add(new PhraseQuery(1, field, "foo", "baz"), Occur.Should).Add(new TermQuery(new Term(field, "bar")), Occur.Should).Add(new TermQuery(new Term(field, "baz")), Occur.Should).Build()), ContainsInAnyOrder(Fmt("0: (%s: '>foo >bar< >baz<< abc')", field)));
        });
    }

    public virtual void TestGraphQueryWithOffsets()
    {
        CheckGraphQuery(FldTextSynonymsPosOffs);
    }

    public virtual void TestGraphQueryWithPositions()
    {
        CheckGraphQuery(FldTextSynonymsPos);
    }

    private void CheckGraphQuery(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, "foo bar baz").Doc(field, "bar foo baz").Doc(field, "bar baz foo").Doc(field, "bar bar bar irrelevant").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new TermQuery(new Term(field, "syn1"))), ContainsInAnyOrder(Fmt("0: (%s: '>foo bar< baz')", field)));

            // [syn2 syn3] = baz
            // so both these queries highlight baz.
            MatcherAssert.AssertThat(Highlights(reader, new TermQuery(new Term(field, "syn3"))), ContainsInAnyOrder(Fmt("0: (%s: 'foo bar >baz<')", field), Fmt("1: (%s: 'bar foo >baz<')", field), Fmt("2: (%s: 'bar >baz< foo')", field)));
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser(field + ":\"syn2 syn3\"", field)), ContainsInAnyOrder(Fmt("0: (%s: 'foo bar >baz<')", field), Fmt("1: (%s: 'bar foo >baz<')", field), Fmt("2: (%s: 'bar >baz< foo')", field)));
            MatcherAssert.AssertThat(Highlights(reader, stdQueryParser(field + ":\"foo syn2 syn3\"", field)), ContainsInAnyOrder(Fmt("1: (%s: 'bar >foo baz<')", field)));
        });
    }

    public virtual void TestSpanQueryWithOffsets()
    {
        CheckSpanQueries(FldTextPosOffs);
    }

    public virtual void TestSpanQueryWithPositions()
    {
        CheckSpanQueries(FldTextPos);
    }

    private void CheckSpanQueries(string field)
    {
        new IndexBuilder(this.ToField).Doc(field, "foo bar baz").Doc(field, "bar foo baz").Doc(field, "bar baz foo").Doc(field, "bar bar bar irrelevant").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, SpanNearQuery.NewOrderedNearQuery(field).AddClause(new SpanTermQuery(new Term(field, "bar"))).AddClause(new SpanTermQuery(new Term(field, "foo"))).Build()), ContainsInAnyOrder(Fmt("1: (%s: '>bar foo< baz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, SpanNearQuery.NewOrderedNearQuery(field).AddClause(new SpanTermQuery(new Term(field, "bar"))).AddGap(1).AddClause(new SpanTermQuery(new Term(field, "foo"))).Build()), ContainsInAnyOrder(Fmt("2: (%s: '>bar baz foo<')", field)));

            MatcherAssert.AssertThat(Highlights(reader, SpanNearQuery.NewUnorderedNearQuery(field).AddClause(new SpanTermQuery(new Term(field, "foo"))).AddClause(new SpanTermQuery(new Term(field, "bar"))).Build()), ContainsInAnyOrder(Fmt("0: (%s: '>foo bar< baz')", field), Fmt("1: (%s: '>bar foo< baz')", field)));

            MatcherAssert.AssertThat(Highlights(reader, SpanNearQuery.NewUnorderedNearQuery(field).AddClause(new SpanTermQuery(new Term(field, "foo"))).AddClause(new SpanTermQuery(new Term(field, "bar"))).SetSlop(1).Build()), ContainsInAnyOrder(Fmt("0: (%s: '>foo bar< baz')", field), Fmt("1: (%s: '>bar foo< baz')", field), Fmt("2: (%s: '>bar baz foo<')", field)));
        });
    }

    /// <summary>
    /// This test runs a term query against a field with no stored positions or offsets. This test
    /// checks the <see cref="OffsetsFromValues"/> strategy that returns highlights over entire indexed
    /// values.
    /// </summary>
    public virtual void TestTextFieldNoPositionsOffsetFromValues()
    {
        string field = FldTextNopos;

        new IndexBuilder(this.ToField).Doc(FldTextNopos, "foo bar").Doc(FldTextNopos, "foo bar", "baz baz").Build(analyzer, reader =>
        {
            IOffsetsRetrievalStrategySupplier defaults = MatchRegionRetriever.ComputeOffsetRetrievalStrategies(reader, analyzer);
            IOffsetsRetrievalStrategySupplier customSuppliers = fld =>
            {
                if (fld.Equals(field))
                {
                    return new OffsetsFromValues(field, analyzer);
                }
                else
                {
                    return defaults(field);
                }
            };

            MatcherAssert.AssertThat(Highlights(customSuppliers, reader, new TermQuery(new Term(field, "bar"))), ContainsInAnyOrder(Fmt("0: (%s: '>foo bar<')", field), Fmt("1: (%s: '>foo bar< | >baz baz<')", field)));
        });
    }

    /// <summary>
    /// <para>
    /// This test runs a term query against a field with no stored positions or offsets.
    /// </para>
    /// <para>
    /// Such field structure is often useful for multivalued "keyword-like" fields.
    /// </para>
    /// </summary>
    public virtual void TestTextFieldNoPositionsOffsetsFromTokens()
    {
        string field = FldTextNopos;

        new IndexBuilder(this.ToField).Doc(fields =>
        {
            fields.Add(FldTextNopos, "foo bar");
            fields.Add(FldTextPos, "bar bar");
        }).Doc(FldTextNopos, "foo bar", "baz bar").Build(analyzer, reader =>
        {
            MatcherAssert.AssertThat(Highlights(reader, new TermQuery(new Term(field, "bar"))), ContainsInAnyOrder(Fmt("0: (%s: 'foo >bar<')", field), Fmt("1: (%s: 'foo >bar< | baz >bar<')", field)));
        });
    }

    private IList<string> Highlights(IndexReader reader, Query query)
    {
        return Highlights(MatchRegionRetriever.ComputeOffsetRetrievalStrategies(reader, analyzer), reader, query);
    }

    private IList<string> Highlights(IOffsetsRetrievalStrategySupplier offsetsStrategySupplier, IndexReader reader, Query query)
    {
        IndexSearcher searcher = new IndexSearcher(reader);
        int maxDocs = 1000;

        Query rewrittenQuery = searcher.Rewrite(query);
        TopDocs topDocs = searcher.Search(rewrittenQuery, maxDocs);

        List<string> highlights = new List<string>();

        AsciiMatchRangeHighlighter formatter = new AsciiMatchRangeHighlighter(analyzer);

        MatchRegionRetriever.MatchOffsetsConsumer highlightCollector = (_, leafReader, leafDocId, _, fieldHighlights) =>
        {
            StringBuilder sb = new StringBuilder();

            Document document = leafReader.GetStoredFields().GetDocument(leafDocId);
            TreeMap<string, IList<OffsetRange>> sortedHighlights = new TreeMap<string, IList<OffsetRange>>();
            foreach (KeyValuePair<string, IList<OffsetRange>> entry in fieldHighlights)
            {
                sortedHighlights[entry.Key] = entry.Value;
            }
            formatter.Apply(document, sortedHighlights).ForEach((field, snippets) =>
            {
                sb.Append(string.Format(Locale.Root, "({0}: '{1}')", field, string.Join(" | ", snippets)));
            });

            if (sb.Length > 0)
            {
                sb.Insert(0, document.Get(FldId) + ": ");
                highlights.Add(sb.ToString());
            }
        };

        Predicate<string> fieldsToLoadUnconditionally = _ => false;
        Predicate<string> fieldsToLoadIfWithHits = _ => true;
        MatchRegionRetriever highlighter = new MatchRegionRetriever(searcher, rewrittenQuery, offsetsStrategySupplier, fieldsToLoadUnconditionally, fieldsToLoadIfWithHits);
        int maxBlocksProcessedInParallel = RandomizedTest.RandomIntBetween(1, 5);
        int maxBlockSize = RandomizedTest.RandomFrom(new int[] { 2, 10, 100 });
        highlighter.HighlightDocuments(new ArrayIntIterator(topDocs.ScoreDocs.Select(scoreDoc => scoreDoc.Doc).Order().ToArray()), highlightCollector, _ => int.MaxValue, maxBlockSize, maxBlocksProcessedInParallel);

        return highlights;
    }

    private sealed class ArrayIntIterator(int[] values) : PrimitiveIterator.OfInt
    {
        private int index;

        public override bool HasNext() => index < values.Length;

        public override int NextInt() => values[index++];
    }

    private static string Fmt(string format, params object[] args)
    {
        int argIndex = 0;
        string netFormat = Regex.Replace(format, "%s", _ => "{" + argIndex++ + "}");
        return string.Format(Locale.Root, netFormat, args);
    }

    private IIndexableField ToField(string name, string value)
    {
        if (name == FldTextNopos)
        {
            return new Field(name, value, TYPE_STORED_NO_POSITIONS);
        }
        else if (name == FldTextPos || name == FldTextSynonymsPos)
        {
            return new TextField(name, value, Field.Store.Yes);
        }
        else if (name == FldTextPosOffs || name == FldTextPosOffs1 || name == FldTextPosOffs2 || name == FldTextSynonymsPosOffs)
        {
            return new Field(name, value, TYPE_STORED_WITH_OFFSETS);
        }
        else
        {
            throw new InvalidOperationException("Don't know how to handle this field: " + name);
        }
    }
}
