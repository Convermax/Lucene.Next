using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Queryparser.Flexible.Standard.Parser;
// javadocs
using Lucene.Queryparser.Util;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Queryparser.Flexible.Precedence;
public class TestPrecedenceQueryParser : LuceneTestCase
{
    public static Analyzer qpAnalyzer;
    [BeforeClass]
    public static void BeforeClass()
    {
        qpAnalyzer = new QPTestAnalyzer();
    }

    [AfterClass]
    public static void AfterClass()
    {
        qpAnalyzer = null;
    }

    public sealed class QPTestFilter : TokenFilter
    {
        /// <summary>
        /// Filter which discards the token 'stop' and which expands the token 'phrase' into 'phrase1
        /// phrase2'
        /// </summary>
        public QPTestFilter(TokenStream @in) : base(@in)
        {
        }

        private bool inPhrase = false;
        private int savedStart = 0;
        private int savedEnd = 0;
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly OffsetAttribute offsetAtt = AddAttribute(typeof(OffsetAttribute));
        public override bool IncrementToken()
        {
            if (inPhrase)
            {
                inPhrase = false;
                termAtt.SetEmpty().Append("phrase2");
                offsetAtt.SetOffset(savedStart, savedEnd);
                return true;
            }
            else
                while (input.IncrementToken())
                    if (termAtt.ToString().Equals("phrase"))
                    {
                        inPhrase = true;
                        savedStart = offsetAtt.StartOffset();
                        savedEnd = offsetAtt.EndOffset();
                        termAtt.SetEmpty().Append("phrase1");
                        offsetAtt.SetOffset(savedStart, savedEnd);
                        return true;
                    }
                    else if (!termAtt.ToString().Equals("stop"))
                        return true;
            return false;
        }

        public override void Reset()
        {
            base.Reset();
            this.inPhrase = false;
            this.savedStart = 0;
            this.savedEnd = 0;
        }
    }

    public sealed class QPTestAnalyzer : Analyzer
    {
        /// <summary>
        /// Filters MockTokenizer with StopFilter.
        /// </summary>
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, new QPTestFilter(tokenizer));
        }
    }

    private int originalMaxClauses;
    public override void SetUp()
    {
        base.SetUp();
        originalMaxClauses = IndexSearcher.GetMaxClauseCount();
    }

    public virtual PrecedenceQueryParser GetParser(Analyzer a)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        PrecedenceQueryParser qp = new PrecedenceQueryParser();
        qp.SetAnalyzer(a);
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.OR);
        return qp;
    }

    public virtual Query GetQuery(string query, Analyzer a)
    {
        return GetParser(a).Parse(query, "field");
    }

    public virtual void AssertQueryEquals(string query, Analyzer a, string result)
    {
        Query q = GetQuery(query, a);
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertMatchNoDocsQuery(string queryString, Analyzer a)
    {
        AssertMatchNoDocsQuery(GetQuery(queryString, a));
    }

    public virtual void AssertMatchNoDocsQuery(Query query)
    {
        if (query is MatchNoDocsQuery)
        {
        }
        else if (query is BooleanQuery && ((BooleanQuery)(query)).Clauses().Count == 0)
        {
        }
        else
        {
            Fail("expected MatchNoDocsQuery or an empty BooleanQuery but got: " + query);
        }
    }

    public virtual void AssertWildcardQueryEquals(string query, string result)
    {
        PrecedenceQueryParser qp = GetParser(null);
        Query q = qp.Parse(query, "field");
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("WildcardQuery /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual Query GetQueryDOA(string query, Analyzer a)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        PrecedenceQueryParser qp = new PrecedenceQueryParser();
        qp.SetAnalyzer(a);
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        return qp.Parse(query, "field");
    }

    public virtual void AssertQueryEqualsDOA(string query, Analyzer a, string result)
    {
        Query q = GetQueryDOA(query, a);
        string s = q.ToString("field");
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void TestSimple()
    {
        AssertQueryEquals("term term term", null, "term term term");
        AssertQueryEquals("türm term term", null, "türm term term");
        AssertQueryEquals("ümlaut", null, "ümlaut");
        AssertQueryEquals("a AND b", null, "+a +b");
        AssertQueryEquals("(a AND b)", null, "+a +b");
        AssertQueryEquals("c OR (a AND b)", null, "c (+a +b)");
        AssertQueryEquals("a AND NOT b", null, "+a -b");
        AssertQueryEquals("a AND -b", null, "+a -b");
        AssertQueryEquals("a AND !b", null, "+a -b");
        AssertQueryEquals("a && b", null, "+a +b");
        AssertQueryEquals("a && ! b", null, "+a -b");
        AssertQueryEquals("a OR b", null, "a b");
        AssertQueryEquals("a || b", null, "a b");
        AssertQueryEquals("+term -term term", null, "+term -term term");
        AssertQueryEquals("foo:term AND field:anotherTerm", null, "+foo:term +anotherterm");
        AssertQueryEquals("term AND \"phrase phrase\"", null, "+term +\"phrase phrase\"");
        AssertQueryEquals("\"hello there\"", null, "\"hello there\"");
        AssertTrue(GetQuery("a AND b", null) is BooleanQuery);
        AssertTrue(GetQuery("hello", null) is TermQuery);
        AssertTrue(GetQuery("\"hello there\"", null) is PhraseQuery);
        AssertQueryEquals("germ term^2.0", null, "germ (term)^2.0");
        AssertQueryEquals("(term)^2.0", null, "(term)^2.0");
        AssertQueryEquals("(germ term)^2.0", null, "(germ term)^2.0");
        AssertQueryEquals("term^2.0", null, "(term)^2.0");
        AssertQueryEquals("term^2", null, "(term)^2.0");
        AssertQueryEquals("\"germ term\"^2.0", null, "(\"germ term\")^2.0");
        AssertQueryEquals("\"term germ\"^2", null, "(\"term germ\")^2.0");
        AssertQueryEquals("(foo OR bar) AND (baz OR boo)", null, "+(foo bar) +(baz boo)");
        AssertQueryEquals("((a OR b) AND NOT c) OR d", null, "(+(a b) -c) d");
        AssertQueryEquals("+(apple \"steve jobs\") -(foo bar baz)", null, "+(apple \"steve jobs\") -(foo bar baz)");
        AssertQueryEquals("+title:(dog OR cat) -author:\"bob dole\"", null, "+(title:dog title:cat) -author:\"bob dole\"");
        PrecedenceQueryParser qp = new PrecedenceQueryParser();
        qp.SetAnalyzer(new MockAnalyzer(Random()));
        // make sure OR is the default:
        AssertEquals(StandardQueryConfigHandler.Operator.OR, qp.GetDefaultOperator());
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        AssertEquals(StandardQueryConfigHandler.Operator.AND, qp.GetDefaultOperator());
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.OR);
        AssertEquals(StandardQueryConfigHandler.Operator.OR, qp.GetDefaultOperator());
        AssertQueryEquals("a OR !b", null, "a -b");
        AssertQueryEquals("a OR ! b", null, "a -b");
        AssertQueryEquals("a OR -b", null, "a -b");
    }

    public virtual void TestPunct()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("a&b", a, "a&b");
        AssertQueryEquals("a&&b", a, "a&&b");
        AssertQueryEquals(".NET", a, ".NET");
    }

    public virtual void TestSlop()
    {
        AssertQueryEquals("\"term germ\"~2", null, "\"term germ\"~2");
        AssertQueryEquals("\"term germ\"~2 flork", null, "\"term germ\"~2 flork");
        AssertQueryEquals("\"term\"~2", null, "term");
        AssertQueryEquals("\" \"~2 germ", null, "germ");
        AssertQueryEquals("\"term germ\"~2^2", null, "(\"term germ\"~2)^2.0");
    }

    public virtual void TestNumber()
    {
        // The numbers go away because SimpleAnalzyer ignores them
        AssertMatchNoDocsQuery("3", null);
        AssertQueryEquals("term 1.0 1 2", null, "term");
        AssertQueryEquals("term term1 term2", null, "term term term");
        Analyzer a = new MockAnalyzer(Random());
        AssertQueryEquals("3", a, "3");
        AssertQueryEquals("term 1.0 1 2", a, "term 1.0 1 2");
        AssertQueryEquals("term term1 term2", a, "term term1 term2");
    }

    public virtual void TestWildcard()
    {
        AssertQueryEquals("term*", null, "term*");
        AssertQueryEquals("term*^2", null, "(term*)^2.0");
        AssertQueryEquals("term~", null, "term~2");
        AssertQueryEquals("term~0.7", null, "term~1");
        AssertQueryEquals("term~^3", null, "(term~2)^3.0");
        AssertQueryEquals("term*germ", null, "term*germ");
        AssertQueryEquals("term*germ^3", null, "(term*germ)^3.0");
        AssertTrue(GetQuery("term*", null) is PrefixQuery);
        AssertTrue(GetQuery("term*^2", null) is BoostQuery);
        AssertTrue(((BoostQuery)(GetQuery("term*^2", null))).GetQuery() is PrefixQuery);
        AssertTrue(GetQuery("term~", null) is FuzzyQuery);
        AssertTrue(GetQuery("term~0.7", null) is FuzzyQuery);
        FuzzyQuery fq = (FuzzyQuery)(GetQuery("term~0.7", null));
        AssertEquals(1, fq.GetMaxEdits());
        AssertEquals(FuzzyQuery.defaultPrefixLength, fq.GetPrefixLength());
        fq = (FuzzyQuery)(GetQuery("term~", null));
        AssertEquals(2, fq.GetMaxEdits());
        AssertEquals(FuzzyQuery.defaultPrefixLength, fq.GetPrefixLength());
        ExpectThrows(typeof(ParseException), (() =>
        {
            // value > 1, throws exception
            GetQuery("term~1.1", null);
        }));
        AssertTrue(GetQuery("term*germ", null) is WildcardQuery);
        /*
         * Tests to see that wild card terms are (or are not) properly lower-cased
         * with propery parser configuration
         */
        // First prefix queries:
        // by default, convert to lowercase:
        AssertWildcardQueryEquals("Term*", "term*");
        // explicitly set lowercase:
        AssertWildcardQueryEquals("term*", "term*");
        AssertWildcardQueryEquals("Term*", "term*");
        AssertWildcardQueryEquals("TERM*", "term*");
        // Then 'full' wildcard queries:
        // by default, convert to lowercase:
        AssertWildcardQueryEquals("Te?m", "te?m");
        // explicitly set lowercase:
        AssertWildcardQueryEquals("te?m", "te?m");
        AssertWildcardQueryEquals("Te?m", "te?m");
        AssertWildcardQueryEquals("TE?M", "te?m");
        AssertWildcardQueryEquals("Te?m*gerM", "te?m*germ");
        // Fuzzy queries:
        AssertWildcardQueryEquals("Term~", "term~2");
        // Range queries:
        AssertWildcardQueryEquals("[A TO C]", "[a TO c]");
    }

    public virtual void TestQPA()
    {
        AssertQueryEquals("term term term", qpAnalyzer, "term term term");
        AssertQueryEquals("term +stop term", qpAnalyzer, "term term");
        AssertQueryEquals("term -stop term", qpAnalyzer, "term term");
        AssertQueryEquals("drop AND stop AND roll", qpAnalyzer, "+drop +roll");
        AssertQueryEquals("term phrase term", qpAnalyzer, "term (phrase1 phrase2) term");
        // note the parens in this next assertion differ from the original
        // QueryParser behavior
        AssertQueryEquals("term AND NOT phrase term", qpAnalyzer, "(+term -(phrase1 phrase2)) term");
        AssertMatchNoDocsQuery("stop", qpAnalyzer);
        AssertMatchNoDocsQuery("stop OR stop AND stop", qpAnalyzer);
        AssertTrue(GetQuery("term term term", qpAnalyzer) is BooleanQuery);
        AssertTrue(GetQuery("term +stop", qpAnalyzer) is TermQuery);
    }

    public virtual void TestRange()
    {
        AssertQueryEquals("[ a TO z]", null, "[a TO z]");
        AssertTrue(GetQuery("[ a TO z]", null) is TermRangeQuery);
        AssertQueryEquals("[ a TO z ]", null, "[a TO z]");
        AssertQueryEquals("{ a TO z}", null, "{a TO z}");
        AssertQueryEquals("{ a TO z }", null, "{a TO z}");
        AssertQueryEquals("{ a TO z }^2.0", null, "({a TO z})^2.0");
        AssertQueryEquals("[ a TO z] OR bar", null, "[a TO z] bar");
        AssertQueryEquals("[ a TO z] AND bar", null, "+[a TO z] +bar");
        AssertQueryEquals("( bar blar { a TO z}) ", null, "bar blar {a TO z}");
        AssertQueryEquals("gack ( bar blar { a TO z}) ", null, "gack (bar blar {a TO z})");
    }

    private string EscapeDateString(string s)
    {
        if (s.Contains(" "))
        {
            return "\"" + s + "\"";
        }
        else
        {
            return s;
        }
    }

    public virtual string GetDate(string s)
    {
        // we use the default Locale since LuceneTestCase randomizes it
        DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, Locale.GetDefault());
        return DateTools.DateToString(df.Parse(s), DateTools.Resolution.DAY);
    }

    private string GetLocalizedDate(int year, int month, int day, bool extendLastDate)
    {
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, Locale.GetDefault());
        Calendar calendar = new GregorianCalendar(TimeZone.GetDefault(), Locale.GetDefault());
        calendar.Set(year, month, day);
        if (extendLastDate)
        {
            calendar[Calendar.HOUR_OF_DAY] = 23;
            calendar[Calendar.MINUTE] = 59;
            calendar[Calendar.SECOND] = 59;
            calendar[Calendar.MILLISECOND] = 999;
        }

        return df.Format(calendar.GetTime());
    }

    public virtual void TestDateRange()
    {
        string startDate = GetLocalizedDate(2002, 1, 1, false);
        string endDate = GetLocalizedDate(2002, 1, 4, false);
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        Calendar endDateExpected = new GregorianCalendar(TimeZone.GetDefault(), Locale.GetDefault());
        endDateExpected.Set(2002, 1, 4, 23, 59, 59);
        endDateExpected[Calendar.MILLISECOND] = 999;
        string defaultField = "default";
        string monthField = "month";
        string hourField = "hour";
        PrecedenceQueryParser qp = new PrecedenceQueryParser(new MockAnalyzer(Random()));
        Dictionary<CharSequence, DateTools.Resolution> fieldMap = new Dictionary();
        // set a field specific date resolution
        fieldMap.Put(monthField, DateTools.Resolution.MONTH);
        qp.SetDateResolutionMap(fieldMap);
        // set default date resolution to MILLISECOND
        qp.SetDateResolution(DateTools.Resolution.MILLISECOND);
        // set second field specific date resolution
        fieldMap.Put(hourField, DateTools.Resolution.HOUR);
        qp.SetDateResolutionMap(fieldMap);
        // for this field no field specific date resolution has been set,
        // so verify if the default resolution is used
        AssertDateRangeQueryEquals(qp, defaultField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.MILLISECOND);
        // verify if field specific date resolutions are used for these two fields
        AssertDateRangeQueryEquals(qp, monthField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.MONTH);
        AssertDateRangeQueryEquals(qp, hourField, startDate, endDate, endDateExpected.GetTime(), DateTools.Resolution.HOUR);
    }

    /// <summary>
    /// for testing DateTools support
    /// </summary>
    private string GetDate(string s, DateTools.Resolution resolution)
    {
        // we use the default Locale since LuceneTestCase randomizes it
        DateFormat df = DateFormat.GetDateInstance(DateFormat.SHORT, Locale.GetDefault());
        return GetDate(df.Parse(s), resolution);
    }

    /// <summary>
    /// for testing DateTools support
    /// </summary>
    private string GetDate(Date d, DateTools.Resolution resolution)
    {
        return DateTools.DateToString(d, resolution);
    }

    public virtual void AssertQueryEquals(PrecedenceQueryParser qp, string field, string query, string result)
    {
        Query q = qp.Parse(query, field);
        string s = q.ToString(field);
        if (!s.Equals(result))
        {
            Fail("Query /" + query + "/ yielded /" + s + "/, expecting /" + result + "/");
        }
    }

    public virtual void AssertDateRangeQueryEquals(PrecedenceQueryParser qp, string field, string startDate, string endDate, Date endDateInclusive, DateTools.Resolution resolution)
    {
        AssertQueryEquals(qp, field, field + ":[" + EscapeDateString(startDate) + " TO " + EscapeDateString(endDate) + "]", "[" + GetDate(startDate, resolution) + " TO " + GetDate(endDateInclusive, resolution) + "]");
        AssertQueryEquals(qp, field, field + ":{" + EscapeDateString(startDate) + " TO " + EscapeDateString(endDate) + "}", "{" + GetDate(startDate, resolution) + " TO " + GetDate(endDate, resolution) + "}");
    }

    public virtual void TestEscaped()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("a\\-b:c", a, "a-b:c");
        AssertQueryEquals("a\\+b:c", a, "a+b:c");
        AssertQueryEquals("a\\:b:c", a, "a:b:c");
        AssertQueryEquals("a\\\\b:c", a, "a\\b:c");
        AssertQueryEquals("a:b\\-c", a, "a:b-c");
        AssertQueryEquals("a:b\\+c", a, "a:b+c");
        AssertQueryEquals("a:b\\:c", a, "a:b:c");
        AssertQueryEquals("a:b\\\\c", a, "a:b\\c");
        AssertQueryEquals("a:b\\-c*", a, "a:b-c*");
        AssertQueryEquals("a:b\\+c*", a, "a:b+c*");
        AssertQueryEquals("a:b\\:c*", a, "a:b:c*");
        AssertQueryEquals("a:b\\\\c*", a, "a:b\\c*");
        AssertQueryEquals("a:b\\-?c", a, "a:b-?c");
        AssertQueryEquals("a:b\\+?c", a, "a:b+?c");
        AssertQueryEquals("a:b\\:?c", a, "a:b:?c");
        AssertQueryEquals("a:b\\\\?c", a, "a:b\\?c");
        AssertQueryEquals("a:b\\-c~", a, "a:b-c~2");
        AssertQueryEquals("a:b\\+c~", a, "a:b+c~2");
        AssertQueryEquals("a:b\\:c~", a, "a:b:c~2");
        AssertQueryEquals("a:b\\\\c~", a, "a:b\\c~2");
        AssertQueryEquals("[ a\\- TO a\\+ ]", null, "[a- TO a+]");
        AssertQueryEquals("[ a\\: TO a\\~ ]", null, "[a: TO a~]");
        AssertQueryEquals("[ a\\\\ TO a\\* ]", null, "[a\\ TO a*]");
    }

    public virtual void TestTabNewlineCarriageReturn()
    {
        AssertQueryEqualsDOA("+weltbank +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \n +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\r+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\r\n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r\n+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r\n +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \r \n +worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("+weltbank\t+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \t+worlbank", null, "+weltbank +worlbank");
        AssertQueryEqualsDOA("weltbank \t +worlbank", null, "+weltbank +worlbank");
    }

    public virtual void TestSimpleDAO()
    {
        AssertQueryEqualsDOA("term term term", null, "+term +term +term");
        AssertQueryEqualsDOA("term +term term", null, "+term +term +term");
        AssertQueryEqualsDOA("term term +term", null, "+term +term +term");
        AssertQueryEqualsDOA("term +term +term", null, "+term +term +term");
        AssertQueryEqualsDOA("-term term term", null, "-term +term +term");
    }

    public virtual void TestBoost()
    {
        CharacterRunAutomaton stopSet = new CharacterRunAutomaton(Automata.MakeString("on"));
        Analyzer oneStopAnalyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, stopSet);
        PrecedenceQueryParser qp = new PrecedenceQueryParser();
        qp.SetAnalyzer(oneStopAnalyzer);
        Query q = qp.Parse("on^1.0", "field");
        AssertNotNull(q);
        q = qp.Parse("\"hello\"^2.0", "field");
        AssertNotNull(q);
        AssertEquals(((BoostQuery)(q)).GetBoost(), (float)(2.0), (float)(0.5));
        q = qp.Parse("hello^2.0", "field");
        AssertNotNull(q);
        AssertEquals(((BoostQuery)(q)).GetBoost(), (float)(2.0), (float)(0.5));
        q = qp.Parse("\"on\"^1.0", "field");
        AssertNotNull(q);
        q = GetParser(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET)).Parse("the^3", "field");
        AssertNotNull(q);
    }

    public virtual void TestException()
    {
        ExpectThrows(typeof(QueryNodeParseException), (() =>
        {
            AssertQueryEquals("\"some phrase", null, "abc");
        }));
    }

    // ParseException expected due to too many boolean clauses
    public virtual void TestBooleanQuery()
    {
        IndexSearcher.SetMaxClauseCount(2);
        ExpectThrows(typeof(QueryNodeException), (() =>
        {
            GetParser(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).Parse("one two three", "field");
        }));
    }

    // LUCENE-792
    public virtual void TestNOT()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("NOT foo AND bar", a, "-foo +bar");
    }

    /// <summary>
    /// This test differs from the original QueryParser, showing how the precedence issue has been
    /// corrected.
    /// </summary>
    public virtual void TestPrecedence()
    {
        PrecedenceQueryParser parser = GetParser(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        Query query1 = parser.Parse("A AND B OR C AND D", "field");
        Query query2 = parser.Parse("(A AND B) OR (C AND D)", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A OR B C", "field");
        query2 = parser.Parse("(A B) C", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A AND B C", "field");
        query2 = parser.Parse("(+A +B) C", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A AND NOT B", "field");
        query2 = parser.Parse("+A -B", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A OR NOT B", "field");
        query2 = parser.Parse("A -B", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A OR NOT B AND C", "field");
        query2 = parser.Parse("A (-B +C)", "field");
        AssertEquals(query1, query2);
        parser.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        query1 = parser.Parse("A AND B OR C AND D", "field");
        query2 = parser.Parse("(A AND B) OR (C AND D)", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A AND B C", "field");
        query2 = parser.Parse("(A B) C", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A AND B C", "field");
        query2 = parser.Parse("(+A +B) C", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A AND NOT B", "field");
        query2 = parser.Parse("+A -B", "field");
        AssertEquals(query1, query2);
        query1 = parser.Parse("A AND NOT B OR C", "field");
        query2 = parser.Parse("(+A -B) OR C", "field");
        AssertEquals(query1, query2);
    }

    public override void TearDown()
    {
        IndexSearcher.SetMaxClauseCount(originalMaxClauses);
        base.TearDown();
    }
}