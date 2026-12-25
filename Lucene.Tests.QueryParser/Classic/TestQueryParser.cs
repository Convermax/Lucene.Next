using System.Globalization;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.QueryParsers.CharStreams;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.QueryParsers.Util;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using static Lucene.Documents.DateTools;
using static Lucene.QueryParsers.Classic.QueryParser;

namespace Lucene.QueryParsers.Classic;

public class TestQueryParser : QueryParserTestBase
{
    protected bool splitOnWhitespace = QueryParser.DefaultSplitOnWhitespace;
    private static readonly string FieldName = "field";
    public class QPTestParser : QueryParser
    {
        public QPTestParser(string f, Analyzer a) : base(f, a)
        {
        }

        protected override Query GetFuzzyQuery(string field, string termStr, float minSimilarity)
        {
            throw new ParseException("Fuzzy queries not allowed");
        }

        protected override Query GetWildcardQuery(string field, string termStr)
        {
            throw new ParseException("Wildcard queries not allowed");
        }
    }

    public virtual QueryParser GetParser(Analyzer a)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        QueryParser qp = new QueryParser(GetDefaultField(), a);
        qp.SetDefaultOperator(QueryParserBase.OrOperator);
        qp.SetSplitOnWhitespace(splitOnWhitespace);
        return qp;
    }

    public override ICommonQueryParserConfiguration GetParserConfig(Analyzer a)
    {
        return GetParser(a);
    }

    public override Query GetQuery(string query, ICommonQueryParserConfiguration cqpC)
    {
        if (Asserts.Enabled && !(cqpC != null))
            throw new InvalidOperationException("Parameter must not be null");
        if (Asserts.Enabled && !(cqpC is QueryParser))
            throw new InvalidOperationException("Parameter must be instance of QueryParser");
        QueryParser qp = (QueryParser)cqpC;
        return qp.Parse(query);
    }

    public override Query GetQuery(string query, Analyzer a)
    {
        return GetParser(a).Parse(query);
    }

    public override bool IsQueryParserException(Exception exception)
    {
        return exception is ParseException;
    }

    public override void SetDefaultOperatorOR(ICommonQueryParserConfiguration cqpC)
    {
        if (Asserts.Enabled && !(cqpC is QueryParser))
            throw new InvalidOperationException("(cqpCisQueryParser)");
        QueryParser qp = (QueryParser)cqpC;
        qp.SetDefaultOperator(Operator.Or);
    }

    public override void SetDefaultOperatorAND(ICommonQueryParserConfiguration cqpC)
    {
        if (Asserts.Enabled && !(cqpC is QueryParser))
            throw new InvalidOperationException("(cqpCisQueryParser)");
        QueryParser qp = (QueryParser)cqpC;
        qp.SetDefaultOperator(Operator.And);
    }

    public override void SetAutoGeneratePhraseQueries(ICommonQueryParserConfiguration cqpC, bool value)
    {
        if (Asserts.Enabled && !(cqpC is QueryParser))
            throw new InvalidOperationException("(cqpCisQueryParser)");
        QueryParser qp = (QueryParser)cqpC;
        qp.SetAutoGeneratePhraseQueries(value);
    }

    public override void SetDateResolution(ICommonQueryParserConfiguration cqpC, ICharSequence field, Resolution value)
    {
        if (Asserts.Enabled && !(cqpC is QueryParser))
            throw new InvalidOperationException("(cqpCisQueryParser)");
        QueryParser qp = (QueryParser)cqpC;
        qp.SetDateResolution(field.ToString(), value);
    }

    public override void TestDefaultOperator()
    {
        QueryParser qp = GetParser(new MockAnalyzer(Random()));
        // make sure OR is the default:
        AssertEquals(QueryParserBase.OrOperator, qp.GetDefaultOperator());
        SetDefaultOperatorAND(qp);
        AssertEquals(QueryParserBase.AndOperator, qp.GetDefaultOperator());
        SetDefaultOperatorOR(qp);
        AssertEquals(QueryParserBase.OrOperator, qp.GetDefaultOperator());
    }

    // LUCENE-2002: when we run javacc to regen QueryParser,
    // we also run a replaceregexp step to fix 2 of the public
    // ctors (change them to protected):
    //
    // protected QueryParser(CharStream stream)
    //
    // protected QueryParser(QueryParserTokenManager tm)
    //
    // This test is here as a safety, in case that ant step
    // doesn't work for some reason.
    public virtual void TestProtectedCtors()
    {
        ExpectThrows<NoSuchMethodException>(typeof(NoSuchMethodException), () => typeof(QueryParser).GetConstructor(typeof(ICharStream)));
        ExpectThrows<NoSuchMethodException>(typeof(NoSuchMethodException), () => typeof(QueryParser).GetConstructor(typeof(QueryParserTokenManager)));
    }

    public virtual void TestFuzzySlopeExtendability()
    {
        QueryParser qp = new AnonymousQueryParser("a", new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        AssertEquals(qp.Parse("a:[11.95 TO 12.95]"), qp.Parse("12.45~1€"));
    }

    private sealed class AnonymousQueryParser : QueryParser
    {
        public AnonymousQueryParser(string f, Analyzer a) : base(f, a)
        {
        }

        internal override Query HandleBareFuzzy(string qfield, Token fuzzySlop, string termImage)
        {
            if (fuzzySlop.image.EndsWith("€"))
            {
                float fms = fuzzyMinSim;
                try
                {
                    fms = float.Parse(fuzzySlop.image.SubstringFromTo(1, fuzzySlop.image.Length - 1), CultureInfo.InvariantCulture);
                }
                catch (Exception)
                {
                }

                float value = float.Parse(termImage, CultureInfo.InvariantCulture);
                return GetRangeQuery(qfield, Convert.ToString(value - fms / 2.0F, CultureInfo.InvariantCulture), Convert.ToString(value + fms / 2.0F, CultureInfo.InvariantCulture), true, true);
            }

            return base.HandleBareFuzzy(qfield, fuzzySlop, termImage);
        }
    }

    public virtual void TestFuzzyDistanceExtendability()
    {
        QueryParser qp = new AnonymousQueryParser1("a", new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        AssertEquals(qp.Parse("term~"), qp.Parse("term~1"));
        AssertEquals(qp.Parse("term~XXX"), qp.Parse("term~1"));
        QueryParser qp2 = new AnonymousQueryParser2("a", new MockAnalyzer(Random(), MockTokenizer.Whitespace, false));
        AssertEquals(qp2.Parse("a~"), qp2.Parse("a~1"));
        AssertEquals(qp2.Parse("ab~"), qp2.Parse("ab~2"));
    }

    private sealed class AnonymousQueryParser1 : QueryParser
    {
        public AnonymousQueryParser1(string f, Analyzer a) : base(f, a)
        {
        }

        protected override float GetFuzzyDistance(Token fuzzySlop, string termStr)
        {
            try
            {
                return float.Parse(fuzzySlop.image.Substring(1));
            }
            catch (Exception)
            {
            }

            // alternative value to the default min similarity
            return 1F;
        }
    }

    private sealed class AnonymousQueryParser2 : QueryParser
    {
        public AnonymousQueryParser2(string f, Analyzer a) : base(f, a)
        {
        }

        protected override float GetFuzzyDistance(Token fuzzySlop, string termStr)
        {
            // distance based on the term length
            return termStr.Length;
        }
    }

    public override void TestStarParsing()
    {
        int[] type = new int[1];
        QueryParser qp = new AnonymousQueryParser3(FieldName, new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), type);
        TermQuery tq;
        tq = (TermQuery)qp.Parse("foo:zoo*");
        AssertEquals("zoo", tq.GetTerm().Text());
        AssertEquals(2, type[0]);
        BoostQuery bq = (BoostQuery)qp.Parse("foo:zoo*^2");
        tq = (TermQuery)bq.GetQuery();
        AssertEquals("zoo", tq.GetTerm().Text());
        AssertEquals(2, type[0]);
        AssertEquals(bq.GetBoost(), 2, 0);
        tq = (TermQuery)qp.Parse("foo:*");
        AssertEquals("*", tq.GetTerm().Text());
        // could be a valid prefix query in the future too
        AssertEquals(1, type[0]);
        bq = (BoostQuery)qp.Parse("foo:*^2");
        tq = (TermQuery)bq.GetQuery();
        AssertEquals("*", tq.GetTerm().Text());
        AssertEquals(1, type[0]);
        AssertEquals(bq.GetBoost(), 2, 0);
        tq = (TermQuery)qp.Parse("*:foo");
        AssertEquals("*", tq.GetTerm().Field());
        AssertEquals("foo", tq.GetTerm().Text());
        AssertEquals(3, type[0]);
        tq = (TermQuery)qp.Parse("*:*");
        AssertEquals("*", tq.GetTerm().Field());
        AssertEquals("*", tq.GetTerm().Text());
        // could be handled as a prefix query in the
        AssertEquals(1, type[0]);
        tq = (TermQuery)qp.Parse("(*:*)");
        AssertEquals("*", tq.GetTerm().Field());
        AssertEquals("*", tq.GetTerm().Text());
        AssertEquals(1, type[0]);
    }

    private sealed class AnonymousQueryParser3 : QueryParser
    {
        protected override Query GetWildcardQuery(string field, string termStr)
        {
            // override error checking of superclass
            type[0] = 1;
            return new TermQuery(new Term(field, termStr));
        }

        protected override Query GetPrefixQuery(string field, string termStr)
        {
            // override error checking of superclass
            type[0] = 2;
            return new TermQuery(new Term(field, termStr));
        }

        protected override Query GetFieldQuery(string field, string queryText, bool quoted)
        {
            type[0] = 3;
            return base.GetFieldQuery(field, queryText, quoted);
        }

        private readonly int[] type;
        public AnonymousQueryParser3(string FIELD, Analyzer a, int[] type) : base(FIELD, a)
        {
            this.type = type;
        }
    }

    // Wildcard queries should not be allowed
    public virtual void TestCustomQueryParserWildcard()
    {
        ExpectThrows<ParseException>(typeof(ParseException), () =>
        {
            new QPTestParser("contents", new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)).Parse("a?t");
        });
    }

    // Fuzzy queries should not be allowed
    public virtual void TestCustomQueryParserFuzzy()
    {
        ExpectThrows<ParseException>(typeof(ParseException), () =>
        {
            new QPTestParser("contents", new MockAnalyzer(Random(), MockTokenizer.Whitespace, false)).Parse("xunit~");
        });
    }

    /// <summary>
    /// query parser that doesn't expand synonyms when users use double quotes
    /// </summary>
    private class SmartQueryParser : QueryParser
    {
        internal Analyzer morePrecise = new Analyzer2();
        public SmartQueryParser() : base(FieldName, new Analyzer1())
        {
        }

        protected override Query GetFieldQuery(string field, string queryText, bool quoted)
        {
            if (quoted)
                return NewFieldQuery(morePrecise, field, queryText, quoted);
            else
                return base.GetFieldQuery(field, queryText, quoted);
        }
    }

    public override void TestNewFieldQuery()
    {
        /* ordinary behavior, synonyms form uncoordinated boolean query */
        QueryParser dumb = new QueryParser(FieldName, new Analyzer1());
        Query expanded = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "dogs")).AddTerm(new Term(FieldName, "dog")).Build();
        AssertEquals(expanded, dumb.Parse("\"dogs\""));
        /* even with the phrase operator the behavior is the same */
        AssertEquals(expanded, dumb.Parse("dogs"));
        /* custom behavior, the synonyms are expanded, unless you use quote operator */
        QueryParser smart = new SmartQueryParser();
        AssertEquals(expanded, smart.Parse("dogs"));
        Query unexpanded = new TermQuery(new Term(FieldName, "dogs"));
        AssertEquals(unexpanded, smart.Parse("\"dogs\""));
    }

    /// <summary>
    /// simple synonyms test
    /// </summary>
    public virtual void TestSynonyms()
    {
        Query expected = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "dogs")).AddTerm(new Term(FieldName, "dog")).Build();
        QueryParser qp = new QueryParser(FieldName, new MockSynonymAnalyzer());
        AssertEquals(expected, qp.Parse("dogs"));
        AssertEquals(expected, qp.Parse("\"dogs\""));
        qp.SetDefaultOperator(Operator.And);
        AssertEquals(expected, qp.Parse("dogs"));
        AssertEquals(expected, qp.Parse("\"dogs\""));
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, qp.Parse("dogs^2"));
        AssertEquals(expected, qp.Parse("\"dogs\"^2"));
    }

    /// <summary>
    /// forms multiphrase query
    /// </summary>
    public virtual void TestSynonymsPhrase()
    {
        MultiPhraseQuery.Builder expectedQBuilder = new MultiPhraseQuery.Builder();
        expectedQBuilder.Add(new Term(FieldName, "old"));
        expectedQBuilder.Add(new Term[] { new Term(FieldName, "dogs"), new Term(FieldName, "dog") });
        QueryParser qp = new QueryParser(FieldName, new MockSynonymAnalyzer());
        AssertEquals(expectedQBuilder.Build(), qp.Parse("\"old dogs\""));
        qp.SetDefaultOperator(Operator.And);
        AssertEquals(expectedQBuilder.Build(), qp.Parse("\"old dogs\""));
        BoostQuery expected = new BoostQuery(expectedQBuilder.Build(), 2F);
        AssertEquals(expected, qp.Parse("\"old dogs\"^2"));
        expectedQBuilder.SetSlop(3);
        expected = new BoostQuery(expectedQBuilder.Build(), 2F);
        AssertEquals(expected, qp.Parse("\"old dogs\"~3^2"));
    }

    /// <summary>
    /// adds synonym of "國" for "国".
    /// </summary>
    protected class MockCJKSynonymFilter : TokenFilter
    {
        internal ICharTermAttribute termAtt;
        internal IPositionIncrementAttribute posIncAtt;
        internal bool addSynonym = false;
        public MockCJKSynonymFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (addSynonym)
            {
                // inject our synonym
                ClearAttributes();
                termAtt.SetEmpty().Append("國");
                posIncAtt.SetPositionIncrement(0);
                addSynonym = false;
                return true;
            }

            if (input.IncrementToken())
            {
                addSynonym = termAtt.ToString().Equals("国");
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    internal class MockCJKSynonymAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new SimpleCJKTokenizer();
            return new TokenStreamComponents(tokenizer, new MockCJKSynonymFilter(tokenizer));
        }
    }

    /// <summary>
    /// simple CJK synonym test
    /// </summary>
    public virtual void TestCJKSynonym()
    {
        Query expected = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        QueryParser qp = new QueryParser(FieldName, new MockCJKSynonymAnalyzer());
        AssertEquals(expected, qp.Parse("国"));
        qp.SetDefaultOperator(Operator.And);
        AssertEquals(expected, qp.Parse("国"));
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, qp.Parse("国^2"));
    }

    /// <summary>
    /// synonyms with default OR operator
    /// </summary>
    public virtual void TestCJKSynonymsOR()
    {
        BooleanQuery.Builder expectedB = new BooleanQuery.Builder();
        expectedB.Add(new TermQuery(new Term(FieldName, "中")), Occur.Should);
        Query inner = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        expectedB.Add(inner, Occur.Should);
        Query expected = expectedB.Build();
        QueryParser qp = new QueryParser(FieldName, new MockCJKSynonymAnalyzer());
        AssertEquals(expected, qp.Parse("中国"));
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, qp.Parse("中国^2"));
    }

    /// <summary>
    /// more complex synonyms with default OR operator
    /// </summary>
    public virtual void TestCJKSynonymsOR2()
    {
        BooleanQuery.Builder expectedB = new BooleanQuery.Builder();
        expectedB.Add(new TermQuery(new Term(FieldName, "中")), Occur.Should);
        SynonymQuery inner = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        expectedB.Add(inner, Occur.Should);
        SynonymQuery inner2 = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        expectedB.Add(inner2, Occur.Should);
        Query expected = expectedB.Build();
        QueryParser qp = new QueryParser(FieldName, new MockCJKSynonymAnalyzer());
        AssertEquals(expected, qp.Parse("中国国"));
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, qp.Parse("中国国^2"));
    }

    /// <summary>
    /// synonyms with default AND operator
    /// </summary>
    public virtual void TestCJKSynonymsAND()
    {
        BooleanQuery.Builder expectedB = new BooleanQuery.Builder();
        expectedB.Add(new TermQuery(new Term(FieldName, "中")), Occur.Must);
        Query inner = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        expectedB.Add(inner, Occur.Must);
        Query expected = expectedB.Build();
        QueryParser qp = new QueryParser(FieldName, new MockCJKSynonymAnalyzer());
        qp.SetDefaultOperator(Operator.And);
        AssertEquals(expected, qp.Parse("中国"));
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, qp.Parse("中国^2"));
    }

    /// <summary>
    /// more complex synonyms with default AND operator
    /// </summary>
    public virtual void TestCJKSynonymsAND2()
    {
        BooleanQuery.Builder expectedB = new BooleanQuery.Builder();
        expectedB.Add(new TermQuery(new Term(FieldName, "中")), Occur.Must);
        Query inner = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        expectedB.Add(inner, Occur.Must);
        Query inner2 = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "国")).AddTerm(new Term(FieldName, "國")).Build();
        expectedB.Add(inner2, Occur.Must);
        Query expected = expectedB.Build();
        QueryParser qp = new QueryParser(FieldName, new MockCJKSynonymAnalyzer());
        qp.SetDefaultOperator(Operator.And);
        AssertEquals(expected, qp.Parse("中国国"));
        expected = new BoostQuery(expected, 2F);
        AssertEquals(expected, qp.Parse("中国国^2"));
    }

    /// <summary>
    /// forms multiphrase query
    /// </summary>
    public virtual void TestCJKSynonymsPhrase()
    {
        MultiPhraseQuery.Builder expectedQBuilder = new MultiPhraseQuery.Builder();
        expectedQBuilder.Add(new Term(FieldName, "中"));
        expectedQBuilder.Add(new Term[] { new Term(FieldName, "国"), new Term(FieldName, "國") });
        QueryParser qp = new QueryParser(FieldName, new MockCJKSynonymAnalyzer());
        qp.SetDefaultOperator(Operator.And);
        AssertEquals(expectedQBuilder.Build(), qp.Parse("\"中国\""));
        Query expected = new BoostQuery(expectedQBuilder.Build(), 2F);
        AssertEquals(expected, qp.Parse("\"中国\"^2"));
        expectedQBuilder.SetSlop(3);
        expected = new BoostQuery(expectedQBuilder.Build(), 2F);
        AssertEquals(expected, qp.Parse("\"中国\"~3^2"));
    }

    // TODO: Remove this specialization once the flexible standard parser gets multi-word synonym
    // support
    public override void TestQPA()
    {
        bool oldSplitOnWhitespace = splitOnWhitespace;
        splitOnWhitespace = false;
        AssertQueryEquals("term phrase term", qpAnalyzer, "term phrase1 phrase2 term");
        ICommonQueryParserConfiguration cqpc = GetParserConfig(qpAnalyzer);
        SetDefaultOperatorAND(cqpc);
        AssertQueryEquals(cqpc, "field", "term phrase term", "+term +phrase1 +phrase2 +term");
        splitOnWhitespace = oldSplitOnWhitespace;
    }

    // TODO: Move to QueryParserTestBase once standard flexible parser gets this capability
    public virtual void TestMultiWordSynonyms()
    {
        QueryParser dumb = new QueryParser("field", new Analyzer1());
        dumb.SetSplitOnWhitespace(false);
        TermQuery guinea = new TermQuery(new Term("field", "guinea"));
        TermQuery pig = new TermQuery(new Term("field", "pig"));
        TermQuery cavy = new TermQuery(new Term("field", "cavy"));
        // A multi-word synonym source will form a graph query for synonyms that formed the graph token
        // stream
        BooleanQuery.Builder synonym = new BooleanQuery.Builder();
        synonym.Add(guinea, Occur.Must);
        synonym.Add(pig, Occur.Must);
        BooleanQuery guineaPig = synonym.Build();
        PhraseQuery phraseGuineaPig = new PhraseQuery.Builder().Add(new Term("field", "guinea")).Add(new Term("field", "pig")).Build();
        BooleanQuery graphQuery = new BooleanQuery.Builder().Add(new BooleanQuery.Builder().Add(guineaPig, Occur.Should).Add(cavy, Occur.Should).Build(), Occur.Should).Build();
        AssertEquals(graphQuery, dumb.Parse("guinea pig"));
        Query synonyms = new BooleanQuery.Builder().Add(new PhraseQuery("field", "guinea", "pig"), Occur.Should).Add(new TermQuery(new Term("field", "cavy")), Occur.Should).Build();
        AssertEquals(synonyms, dumb.Parse("\"guinea pig\""));
        // custom behavior, the synonyms are expanded, unless you use quote operator
        QueryParser smart = new SmartQueryParser();
        smart.SetSplitOnWhitespace(false);
        graphQuery = new BooleanQuery.Builder().Add(new BooleanQuery.Builder().Add(guineaPig, Occur.Should).Add(cavy, Occur.Should).Build(), Occur.Should).Build();
        AssertEquals(graphQuery, smart.Parse("guinea pig"));
        AssertEquals(phraseGuineaPig, smart.Parse("\"guinea pig\""));
        // with the AND operator
        dumb.SetDefaultOperator(Operator.And);
        BooleanQuery graphAndQuery = new BooleanQuery.Builder().Add(new BooleanQuery.Builder().Add(guineaPig, Occur.Should).Add(cavy, Occur.Should).Build(), Occur.Must).Build();
        AssertEquals(graphAndQuery, dumb.Parse("guinea pig"));
        graphAndQuery = new BooleanQuery.Builder().Add(new BooleanQuery.Builder().Add(guineaPig, Occur.Should).Add(cavy, Occur.Should).Build(), Occur.Must).Add(cavy, Occur.Must).Build();
        AssertEquals(graphAndQuery, dumb.Parse("guinea pig cavy"));
    }

    public virtual void TestEnableGraphQueries()
    {
        QueryParser dumb = new QueryParser("field", new Analyzer1());
        dumb.SetSplitOnWhitespace(false);
        dumb.SetEnableGraphQueries(false);
        TermQuery pig = new TermQuery(new Term("field", "pig"));
        // A multi-word synonym source will just form a boolean query when graph queries are disabled:
        Query inner = new SynonymQuery.Builder("field").AddTerm(new Term("field", "cavy")).AddTerm(new Term("field", "guinea")).Build();
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        b.Add(inner, Occur.Should);
        b.Add(pig, Occur.Should);
        BooleanQuery query = b.Build();
        AssertEquals(query, dumb.Parse("guinea pig"));
    }

    // TODO: Move to QueryParserTestBase once standard flexible parser gets this capability
    public virtual void TestOperatorsAndMultiWordSynonyms()
    {
        Analyzer a = new MockSynonymAnalyzer();
        bool oldSplitOnWhitespace = splitOnWhitespace;
        splitOnWhitespace = false;
        // Operators should interrupt multiword analysis of adjacent words if they associate
        AssertQueryEquals("+guinea pig", a, "+guinea pig");
        AssertQueryEquals("-guinea pig", a, "-guinea pig");
        AssertQueryEquals("!guinea pig", a, "-guinea pig");
        AssertQueryEquals("guinea* pig", a, "guinea* pig");
        AssertQueryEquals("guinea? pig", a, "guinea? pig");
        AssertQueryEquals("guinea~2 pig", a, "guinea~2 pig");
        AssertQueryEquals("guinea^2 pig", a, "(guinea)^2.0 pig");
        AssertQueryEquals("guinea +pig", a, "guinea +pig");
        AssertQueryEquals("guinea -pig", a, "guinea -pig");
        AssertQueryEquals("guinea !pig", a, "guinea -pig");
        AssertQueryEquals("guinea pig*", a, "guinea pig*");
        AssertQueryEquals("guinea pig?", a, "guinea pig?");
        AssertQueryEquals("guinea pig~2", a, "guinea pig~2");
        AssertQueryEquals("guinea pig^2", a, "guinea (pig)^2.0");
        AssertQueryEquals("field:guinea pig", a, "guinea pig");
        AssertQueryEquals("guinea field:pig", a, "guinea pig");
        AssertQueryEquals("NOT guinea pig", a, "-guinea pig");
        AssertQueryEquals("guinea NOT pig", a, "guinea -pig");
        AssertQueryEquals("guinea pig AND dogs", a, "guinea +pig +Synonym(dog dogs)");
        AssertQueryEquals("dogs AND guinea pig", a, "+Synonym(dog dogs) +guinea pig");
        AssertQueryEquals("guinea pig && dogs", a, "guinea +pig +Synonym(dog dogs)");
        AssertQueryEquals("dogs && guinea pig", a, "+Synonym(dog dogs) +guinea pig");
        AssertQueryEquals("guinea pig OR dogs", a, "guinea pig Synonym(dog dogs)");
        AssertQueryEquals("dogs OR guinea pig", a, "Synonym(dog dogs) guinea pig");
        AssertQueryEquals("guinea pig || dogs", a, "guinea pig Synonym(dog dogs)");
        AssertQueryEquals("dogs || guinea pig", a, "Synonym(dog dogs) guinea pig");
        AssertQueryEquals("\"guinea\" pig", a, "guinea pig");
        AssertQueryEquals("guinea \"pig\"", a, "guinea pig");
        AssertQueryEquals("(guinea) pig", a, "guinea pig");
        AssertQueryEquals("guinea (pig)", a, "guinea pig");
        AssertQueryEquals("/guinea/ pig", a, "/guinea/ pig");
        AssertQueryEquals("guinea /pig/", a, "guinea /pig/");
        // Operators should not interrupt multiword analysis if not don't associate
        AssertQueryEquals("(guinea pig)", a, "((+guinea +pig) cavy)");
        AssertQueryEquals("+(guinea pig)", a, "+(((+guinea +pig) cavy))");
        AssertQueryEquals("-(guinea pig)", a, "-(((+guinea +pig) cavy))");
        AssertQueryEquals("!(guinea pig)", a, "-(((+guinea +pig) cavy))");
        AssertQueryEquals("NOT (guinea pig)", a, "-(((+guinea +pig) cavy))");
        AssertQueryEquals("(guinea pig)^2", a, "(((+guinea +pig) cavy))^2.0");
        AssertQueryEquals("field:(guinea pig)", a, "((+guinea +pig) cavy)");
        AssertQueryEquals("+small guinea pig", a, "+small (((+guinea +pig) cavy))");
        AssertQueryEquals("-small guinea pig", a, "-small (((+guinea +pig) cavy))");
        AssertQueryEquals("!small guinea pig", a, "-small (((+guinea +pig) cavy))");
        AssertQueryEquals("NOT small guinea pig", a, "-small (((+guinea +pig) cavy))");
        AssertQueryEquals("small* guinea pig", a, "small* (((+guinea +pig) cavy))");
        AssertQueryEquals("small? guinea pig", a, "small? (((+guinea +pig) cavy))");
        AssertQueryEquals("\"small\" guinea pig", a, "small (((+guinea +pig) cavy))");
        AssertQueryEquals("guinea pig +running", a, "(((+guinea +pig) cavy)) +running");
        AssertQueryEquals("guinea pig -running", a, "(((+guinea +pig) cavy)) -running");
        AssertQueryEquals("guinea pig !running", a, "(((+guinea +pig) cavy)) -running");
        AssertQueryEquals("guinea pig NOT running", a, "(((+guinea +pig) cavy)) -running");
        AssertQueryEquals("guinea pig running*", a, "(((+guinea +pig) cavy)) running*");
        AssertQueryEquals("guinea pig running?", a, "(((+guinea +pig) cavy)) running?");
        AssertQueryEquals("guinea pig \"running\"", a, "(((+guinea +pig) cavy)) running");
        AssertQueryEquals("\"guinea pig\"~2", a, "\"guinea pig\" cavy");
        AssertQueryEquals("field:\"guinea pig\"", a, "\"guinea pig\" cavy");
        splitOnWhitespace = oldSplitOnWhitespace;
    }

    public virtual void TestOperatorsAndMultiWordSynonymsSplitOnWhitespace()
    {
        Analyzer a = new MockSynonymAnalyzer();
        bool oldSplitOnWhitespace = splitOnWhitespace;
        splitOnWhitespace = true;
        AssertQueryEquals("+guinea pig", a, "+guinea pig");
        AssertQueryEquals("-guinea pig", a, "-guinea pig");
        AssertQueryEquals("!guinea pig", a, "-guinea pig");
        AssertQueryEquals("guinea* pig", a, "guinea* pig");
        AssertQueryEquals("guinea? pig", a, "guinea? pig");
        AssertQueryEquals("guinea~2 pig", a, "guinea~2 pig");
        AssertQueryEquals("guinea^2 pig", a, "(guinea)^2.0 pig");
        AssertQueryEquals("guinea +pig", a, "guinea +pig");
        AssertQueryEquals("guinea -pig", a, "guinea -pig");
        AssertQueryEquals("guinea !pig", a, "guinea -pig");
        AssertQueryEquals("guinea pig*", a, "guinea pig*");
        AssertQueryEquals("guinea pig?", a, "guinea pig?");
        AssertQueryEquals("guinea pig~2", a, "guinea pig~2");
        AssertQueryEquals("guinea pig^2", a, "guinea (pig)^2.0");
        AssertQueryEquals("field:guinea pig", a, "guinea pig");
        AssertQueryEquals("guinea field:pig", a, "guinea pig");
        AssertQueryEquals("NOT guinea pig", a, "-guinea pig");
        AssertQueryEquals("guinea NOT pig", a, "guinea -pig");
        AssertQueryEquals("guinea pig AND dogs", a, "guinea +pig +Synonym(dog dogs)");
        AssertQueryEquals("dogs AND guinea pig", a, "+Synonym(dog dogs) +guinea pig");
        AssertQueryEquals("guinea pig && dogs", a, "guinea +pig +Synonym(dog dogs)");
        AssertQueryEquals("dogs && guinea pig", a, "+Synonym(dog dogs) +guinea pig");
        AssertQueryEquals("guinea pig OR dogs", a, "guinea pig Synonym(dog dogs)");
        AssertQueryEquals("dogs OR guinea pig", a, "Synonym(dog dogs) guinea pig");
        AssertQueryEquals("guinea pig || dogs", a, "guinea pig Synonym(dog dogs)");
        AssertQueryEquals("dogs || guinea pig", a, "Synonym(dog dogs) guinea pig");
        AssertQueryEquals("\"guinea\" pig", a, "guinea pig");
        AssertQueryEquals("guinea \"pig\"", a, "guinea pig");
        AssertQueryEquals("(guinea) pig", a, "guinea pig");
        AssertQueryEquals("guinea (pig)", a, "guinea pig");
        AssertQueryEquals("/guinea/ pig", a, "/guinea/ pig");
        AssertQueryEquals("guinea /pig/", a, "guinea /pig/");
        AssertQueryEquals("(guinea pig)", a, "guinea pig");
        AssertQueryEquals("+(guinea pig)", a, "+(guinea pig)");
        AssertQueryEquals("-(guinea pig)", a, "-(guinea pig)");
        AssertQueryEquals("!(guinea pig)", a, "-(guinea pig)");
        AssertQueryEquals("NOT (guinea pig)", a, "-(guinea pig)");
        AssertQueryEquals("(guinea pig)^2", a, "(guinea pig)^2.0");
        AssertQueryEquals("field:(guinea pig)", a, "guinea pig");
        AssertQueryEquals("+small guinea pig", a, "+small guinea pig");
        AssertQueryEquals("-small guinea pig", a, "-small guinea pig");
        AssertQueryEquals("!small guinea pig", a, "-small guinea pig");
        AssertQueryEquals("NOT small guinea pig", a, "-small guinea pig");
        AssertQueryEquals("small* guinea pig", a, "small* guinea pig");
        AssertQueryEquals("small? guinea pig", a, "small? guinea pig");
        AssertQueryEquals("\"small\" guinea pig", a, "small guinea pig");
        AssertQueryEquals("guinea pig +running", a, "guinea pig +running");
        AssertQueryEquals("guinea pig -running", a, "guinea pig -running");
        AssertQueryEquals("guinea pig !running", a, "guinea pig -running");
        AssertQueryEquals("guinea pig NOT running", a, "guinea pig -running");
        AssertQueryEquals("guinea pig running*", a, "guinea pig running*");
        AssertQueryEquals("guinea pig running?", a, "guinea pig running?");
        AssertQueryEquals("guinea pig \"running\"", a, "guinea pig running");
        AssertQueryEquals("\"guinea pig\"~2", a, "\"guinea pig\" cavy");
        AssertQueryEquals("field:\"guinea pig\"", a, "\"guinea pig\" cavy");
        splitOnWhitespace = oldSplitOnWhitespace;
    }

    public virtual void TestDefaultSplitOnWhitespace()
    {
        QueryParser parser = new QueryParser("field", new Analyzer1());
        // default is false
        AssertFalse(parser.GetSplitOnWhitespace());
        // A multi-word synonym source will form a synonym query for the same-starting-position tokens
        TermQuery guinea = new TermQuery(new Term("field", "guinea"));
        TermQuery pig = new TermQuery(new Term("field", "pig"));
        TermQuery cavy = new TermQuery(new Term("field", "cavy"));
        // A multi-word synonym source will form a graph query for synonyms that formed the graph token
        // stream
        BooleanQuery.Builder synonym = new BooleanQuery.Builder();
        synonym.Add(guinea, Occur.Must);
        synonym.Add(pig, Occur.Must);
        BooleanQuery guineaPig = synonym.Build();
        BooleanQuery graphQuery = new BooleanQuery.Builder().Add(new BooleanQuery.Builder().Add(guineaPig, Occur.Should).Add(cavy, Occur.Should).Build(), Occur.Should).Build();
        AssertEquals(graphQuery, parser.Parse("guinea pig"));
        bool oldSplitOnWhitespace = splitOnWhitespace;
        splitOnWhitespace = QueryParser.DefaultSplitOnWhitespace;
        AssertQueryEquals("guinea pig", new MockSynonymAnalyzer(), "((+guinea +pig) cavy)");
        splitOnWhitespace = oldSplitOnWhitespace;
    }

    public virtual void TestWildcardAlone()
    {
        // seems like crazy edge case, but can be useful in concordance
        QueryParser parser = new QueryParser(FieldName, new ASCIIAnalyzer());
        parser.SetAllowLeadingWildcard(false);
        ExpectThrows<ParseException>(typeof(ParseException), () =>
        {
            parser.Parse("*");
        });
        QueryParser parser2 = new QueryParser("*", new ASCIIAnalyzer());
        parser2.SetAllowLeadingWildcard(false);
        AssertEquals(MatchAllDocsQuery.Instance, parser2.Parse("*"));
    }

    public virtual void TestWildCardEscapes()
    {
        Analyzer a = new ASCIIAnalyzer();
        QueryParser parser = new QueryParser(FieldName, a);
        AssertTrue(IsAHit(parser.Parse("mö*tley"), "moatley", a));
        // need to have at least one genuine wildcard to trigger the wildcard analysis
        // hence the * before the y
        AssertTrue(IsAHit(parser.Parse("mö\\*tl*y"), "mo*tley", a));
        // escaped backslash then true wildcard
        AssertTrue(IsAHit(parser.Parse("mö\\\\*tley"), "mo\\atley", a));
        // escaped wildcard then true wildcard
        AssertTrue(IsAHit(parser.Parse("mö\\??ley"), "mo?tley", a));
        // the first is an escaped * which should yield a miss
        AssertFalse(IsAHit(parser.Parse("mö\\*tl*y"), "moatley", a));
    }

    public virtual void TestWildcardDoesNotNormalizeEscapedChars()
    {
        Analyzer asciiAnalyzer = new ASCIIAnalyzer();
        Analyzer keywordAnalyzer = new MockAnalyzer(Random());
        QueryParser parser = new QueryParser(FieldName, asciiAnalyzer);
        AssertTrue(IsAHit(parser.Parse("e*e"), "étude", asciiAnalyzer));
        AssertTrue(IsAHit(parser.Parse("é*e"), "etude", asciiAnalyzer));
        AssertFalse(IsAHit(parser.Parse("\\é*e"), "etude", asciiAnalyzer));
        AssertTrue(IsAHit(parser.Parse("\\é*e"), "étude", keywordAnalyzer));
    }

    public virtual void TestWildCardQuery()
    {
        Analyzer a = new ASCIIAnalyzer();
        QueryParser parser = new QueryParser(FieldName, a);
        parser.SetAllowLeadingWildcard(true);
        AssertEquals("*bersetzung uber*ung", parser.Parse("*bersetzung über*ung").ToString(FieldName));
        parser.SetAllowLeadingWildcard(false);
        AssertEquals("(motley crue) motl?* cru?", parser.Parse("Mötley Crüe Mötl?* Crü?").ToString(FieldName));
        AssertEquals("(renee zellweger) ren?? zellw?ger", parser.Parse("Renée Zellweger Ren?? Zellw?ger").ToString(FieldName));
    }

    public virtual void TestPrefixQuery()
    {
        Analyzer a = new ASCIIAnalyzer();
        QueryParser parser = new QueryParser(FieldName, a);
        AssertEquals("ubersetzung ubersetz*", parser.Parse("übersetzung übersetz*").ToString(FieldName));
        AssertEquals("(motley crue) motl* cru*", parser.Parse("Mötley Crüe Mötl* crü*").ToString(FieldName));
        AssertEquals("rene? zellw*", parser.Parse("René? Zellw*").ToString(FieldName));
    }

    public virtual void TestRangeQuery()
    {
        Analyzer a = new ASCIIAnalyzer();
        QueryParser parser = new QueryParser(FieldName, a);
        AssertEquals("[aa TO bb]", parser.Parse("[aa TO bb]").ToString(FieldName));
        AssertEquals("{anais TO zoe}", parser.Parse("{Anaïs TO Zoé}").ToString(FieldName));
    }

    public virtual void TestFuzzyQuery()
    {
        Analyzer a = new ASCIIAnalyzer();
        QueryParser parser = new QueryParser(FieldName, a);
        AssertEquals("ubersetzung ubersetzung~1", parser.Parse("Übersetzung Übersetzung~0.9").ToString(FieldName));
        AssertEquals("(motley crue) motley~1 crue~2", parser.Parse("Mötley Crüe Mötley~0.75 Crüe~0.5").ToString(FieldName));
        AssertEquals("(renee zellweger) renee~0 zellweger~2", parser.Parse("Renée Zellweger Renée~0.9 Zellweger~").ToString(FieldName));
    }

    internal sealed class FoldingFilter : TokenFilter
    {
        internal readonly ICharTermAttribute termAtt;
        public FoldingFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                char[] term = termAtt.Buffer;
                for (int i = 0; i < term.Length; i++)
                    switch (term[i])
                    {
                        case 'ü':
                            term[i] = 'u';
                            break;
                        case 'ö':
                            term[i] = 'o';
                            break;
                        case 'é':
                            term[i] = 'e';
                            break;
                        case 'ï':
                            term[i] = 'i';
                            break;
                    }

                return true;
            }
            else
            {
                return false;
            }
        }
    }

    internal sealed class ASCIIAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer result = new MockTokenizer(MockTokenizer.Whitespace, true);
            return new TokenStreamComponents(result, new FoldingFilter(result));
        }

        public override TokenStream Normalize(string fieldName, TokenStream @in)
        {
            return new FoldingFilter(new MockLowerCaseFilter(@in));
        }
    }

    // LUCENE-4176
    public virtual void TestByteTerms()
    {
        string s = "เข";
        Analyzer analyzer = new MockBytesAnalyzer();
        QueryParser qp = new QueryParser(FieldName, analyzer);
        AssertTrue(IsAHit(qp.Parse("[เข TO เข]"), s, analyzer));
        AssertTrue(IsAHit(qp.Parse("เข~1"), s, analyzer));
        AssertTrue(IsAHit(qp.Parse("เข*"), s, analyzer));
        AssertTrue(IsAHit(qp.Parse("เ*"), s, analyzer));
        AssertTrue(IsAHit(qp.Parse("เ??"), s, analyzer));
    }

    // LUCENE-7533
    public virtual void Test_splitOnWhitespace_with_autoGeneratePhraseQueries()
    {
        QueryParser qp = new QueryParser(FieldName, new MockAnalyzer(Random()));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            qp.SetSplitOnWhitespace(false);
            qp.SetAutoGeneratePhraseQueries(true);
        });
        QueryParser qp2 = new QueryParser(FieldName, new MockAnalyzer(Random()));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            qp2.SetSplitOnWhitespace(true);
            qp2.SetAutoGeneratePhraseQueries(true);
            qp2.SetSplitOnWhitespace(false);
        });
    }

    private bool IsAHit(Query q, string content, Analyzer analyzer)
    {
        Directory ramDir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), ramDir, analyzer);
        Document doc = new Document();
        FieldType fieldType = new FieldType();
        fieldType.SetIndexOptions(IndexOptions.DocsAndFreqsAndPositions);
        fieldType.SetTokenized(true);
        fieldType.SetStored(true);
        Field field = new Field(FieldName, content, fieldType);
        doc.Add(field);
        writer.AddDocument(doc);
        writer.Dispose();
        DirectoryReader ir = DirectoryReader.Open(ramDir);
        IndexSearcher @is = new IndexSearcher(ir);
        long hits = @is.Count(q);
        ir.Dispose();
        ramDir.Dispose();
        if (hits == 1)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    protected override string MultiTermGroup(string str)
    {
        return "(" + str + ")";
    }

    protected override string MultiTermGroupDAO(string str)
    {
        return "+(" + str + ")";
    }
}
