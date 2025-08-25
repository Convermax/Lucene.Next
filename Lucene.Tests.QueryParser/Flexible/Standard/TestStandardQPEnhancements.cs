using Lucene.Analysis;
using Lucene.Queryparser.Charstream;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Parser;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Flexible.Standard;
public class TestStandardQPEnhancements : LuceneTestCase
{
    protected static readonly string FLD_DEFAULT = "defaultField";
    protected static readonly string FLD_WHITESPACE = "whitespaceField";
    internal StandardQueryParser GetQueryParser()
    {
        var analyzer = new AnonymousAnalyzer();
        var qp = new StandardQueryParser(analyzer);
        qp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        qp.SetMultiFields(new string[] { });
        return qp;
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, true));
        }
    }

    [Test]
    public virtual void TestMinShouldMatchOperator()
    {
        Query parsed = ParsedQuery(String.Format(Locale.ROOT, "(%s:foo OR %s:bar OR %s:baz)@2", FLD_WHITESPACE, FLD_WHITESPACE, FLD_WHITESPACE));
        MatcherAssert.AssertThat(((BooleanQuery)(parsed)).GetMinimumNumberShouldMatch(), Matchers.EqualTo(2));
    }

    [Test]
    public virtual void TestAtLeast()
    {
        CheckIntervalQueryNode("fn:atleast(3 FOO BAR baz)");
    }

    [Test]
    public virtual void TestMaxWidth()
    {
        CheckIntervalQueryNode("fn:maxwidth(3 fn:atleast(2 foo bar baz))");
    }

    [Test]
    public virtual void TestQuotedTerm()
    {
        CheckIntervalQueryNode("fn:atleast(2 \"foo\" \"BAR baz\")");
    }

    [Test]
    public virtual void TestMaxGaps()
    {
        CheckIntervalQueryNode("fn:maxgaps(2 fn:unordered(foo BAR baz))");
    }

    [Test]
    public virtual void TestOrdered()
    {
        CheckIntervalQueryNode("fn:ordered(foo BAR baz)");
    }

    [Test]
    public virtual void TestUnordered()
    {
        CheckIntervalQueryNode("fn:unordered(foo BAR baz)");
    }

    [Test]
    public virtual void TestOr()
    {
        CheckIntervalQueryNode("fn:or(foo baz)");
    }

    [Test]
    public virtual void TestWildcard()
    {
        CheckIntervalQueryNode("fn:wildcard(foo*)");
        // Explicit maxExpansions.
        CheckIntervalQueryNode("fn:wildcard(foo* 128)");
    }

    [Test]
    public virtual void TestPhrase()
    {
        CheckIntervalQueryNode("fn:phrase(abc def fn:or(baz boo))");
    }

    [Test]
    public virtual void TestBefore()
    {
        CheckIntervalQueryNode("fn:before(abc fn:ordered(foo bar))");
    }

    [Test]
    public virtual void TestAfter()
    {
        CheckIntervalQueryNode("fn:after(abc fn:ordered(foo bar))");
    }

    [Test]
    public virtual void TestContaining()
    {
        CheckIntervalQueryNode("fn:containing(big small)");
    }

    [Test]
    public virtual void TestContainedBy()
    {
        CheckIntervalQueryNode("fn:containedBy(small big)");
    }

    [Test]
    public virtual void TestNotContaining()
    {
        CheckIntervalQueryNode("fn:notContaining(minuend subtrahend)");
    }

    [Test]
    public virtual void TestNotContainedBy()
    {
        CheckIntervalQueryNode("fn:notContainedBy(small big)");
    }

    [Test]
    public virtual void TestWithin()
    {
        CheckIntervalQueryNode("fn:within(small 2 fn:ordered(big foo))");
    }

    [Test]
    public virtual void TestNotWithin()
    {
        CheckIntervalQueryNode("fn:notWithin(small 2 fn:ordered(big foo))");
    }

    [Test]
    public virtual void TestOverlapping()
    {
        CheckIntervalQueryNode("fn:overlapping(fn:ordered(big foo) small)");
    }

    [Test]
    public virtual void TestNonOverlapping()
    {
        CheckIntervalQueryNode("fn:nonOverlapping(fn:ordered(big foo) small)");
    }

    [Test]
    public virtual void TestUnorderedNoOverlaps()
    {
        CheckIntervalQueryNode("fn:unorderedNoOverlaps(fn:ordered(big foo) small)");
    }

    [Test]
    public virtual void TestExtend()
    {
        CheckIntervalQueryNode("fn:extend(fn:ordered(big foo) 2 5)");
    }

    [Test]
    public virtual void TestFuzzy()
    {
        CheckIntervalQueryNode("fn:fuzzyTerm(dfe)");
        // Explicit maxEdits
        CheckIntervalQueryNode("fn:fuzzyTerm(dfe 2)");
        // Explicit maxExpansions
        CheckIntervalQueryNode("fn:fuzzyTerm(dfe 2 128)");
    }

    protected virtual void CheckIntervalQueryNode(string query)
    {
        // Check raw parser first.
        var syntaxParser = new StandardSyntaxParser(new FastCharStream(new System.IO.StringReader(query)));
        QueryNode queryNode = syntaxParser.TopLevelQuery(FLD_DEFAULT);
        MatcherAssert.AssertThat(queryNode, Matchers.InstanceOf(typeof(IntervalQueryNode)));
        var queryParser = GetQueryParser();
        Query parsedQuery;
        if (RandomizedTest.RandomBoolean())
        {
            queryParser.SetMultiFields(new string[] { FLD_DEFAULT });
            parsedQuery = queryParser.Parse(query, null);
        }
        else
        {
            parsedQuery = queryParser.Parse(query, FLD_DEFAULT);
        }

        MatcherAssert.AssertThat(parsedQuery, Matchers.NotNullValue());
        // Emit toString() for visual diagnostics.
        IntervalQueryNode intervalQueryNode = (IntervalQueryNode)(queryNode);
        intervalQueryNode.SetAnalyzer(queryParser.GetAnalyzer());
        System.@out.Printf(Locale.ROOT, "query: %s%n  node: %s%n  query: %s%n", query, queryNode, parsedQuery);
    }

    protected virtual string Parsed(string query)
    {
        return ParsedQuery(query).ToString("<no-default>");
    }

    protected virtual Query ParsedQuery(string query)
    {
        return GetQueryParser().Parse(query, null);
    }
}