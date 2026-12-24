using Lucene.Analysis;
using static Lucene.Document.DateTools;
using Lucene.Index;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Standard.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Util;
using Lucene.Search;
using Lucene.Tests.Analysis;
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

public class TestStandardQP : QueryParserTestBase
{
    public virtual StandardQueryParser GetParser(Analyzer a)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        StandardQueryParser qp = new StandardQueryParser(a);
        qp.SetDefaultOperator(Operator.OR);
        return qp;
    }

    public virtual Query Parse(string query, StandardQueryParser qp)
    {
        return qp.Parse(query, GetDefaultField());
    }

    public override CommonQueryParserConfiguration GetParserConfig(Analyzer a)
    {
        return GetParser(a);
    }

    public override Query GetQuery(string query, CommonQueryParserConfiguration cqpC)
    {
        if (Asserts.Enabled && !(cqpC != null))
            throw new InvalidOperationException("Parameter must not be null");
        if (Asserts.Enabled && !((cqpC is StandardQueryParser)))
            throw new InvalidOperationException("Parameter must be instance of StandardQueryParser");
        StandardQueryParser qp = (StandardQueryParser)(cqpC);
        return Parse(query, qp);
    }

    public override Query GetQuery(string query, Analyzer a)
    {
        return Parse(query, GetParser(a));
    }

    public override bool IsQueryParserException(Exception exception)
    {
        return exception is QueryNodeException;
    }

    public override void SetDefaultOperatorOR(CommonQueryParserConfiguration cqpC)
    {
        if (Asserts.Enabled && !((cqpC is StandardQueryParser)))
            throw new InvalidOperationException("(cqpCisStandardQueryParser)");
        StandardQueryParser qp = (StandardQueryParser)(cqpC);
        qp.SetDefaultOperator(Operator.OR);
    }

    public override void SetDefaultOperatorAND(CommonQueryParserConfiguration cqpC)
    {
        if (Asserts.Enabled && !((cqpC is StandardQueryParser)))
            throw new InvalidOperationException("(cqpCisStandardQueryParser)");
        StandardQueryParser qp = (StandardQueryParser)(cqpC);
        qp.SetDefaultOperator(Operator.AND);
    }

    public override void SetAutoGeneratePhraseQueries(CommonQueryParserConfiguration cqpC, bool value)
    {
        throw new NotSupportedException();
    }

    public override void SetDateResolution(CommonQueryParserConfiguration cqpC, CharSequence field, Resolution value)
    {
        if (Asserts.Enabled && !((cqpC is StandardQueryParser)))
            throw new InvalidOperationException("(cqpCisStandardQueryParser)");
        StandardQueryParser qp = (StandardQueryParser)(cqpC);
        qp.GetDateResolutionMap().Put(field, value);
    }

    public override void TestOperatorVsWhitespace()
    {
        // LUCENE-2566 is not implemented for StandardQueryParser
        // TODO implement LUCENE-2566 and remove this (override)method
        Analyzer a = new AnonymousAnalyzer();
        AssertQueryEquals("a - b", a, "a -b");
        AssertQueryEquals("a + b", a, "a +b");
        AssertQueryEquals("a ! b", a, "a -b");
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, false));
        }
    }

    public override void TestRangeWithPhrase()
    {
        // StandardSyntaxParser does not differentiate between a term and a
        // one-term-phrase in a range query.
        // Is this an issue? Should StandardSyntaxParser mark the text as
        // wasEscaped=true ?
        AssertQueryEquals("[\\* TO \"*\"]", null, "[\\* TO *]");
    }

    public override void TestEscapedVsQuestionMarkAsWildcard()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        AssertQueryEquals("a:b\\-?c", a, "a:b-?c");
        AssertQueryEquals("a:b\\+?c", a, "a:b+?c");
        AssertQueryEquals("a:b\\:?c", a, "a:b:?c");
        AssertQueryEquals("a:b\\\\?c", a, "a:b\\?c");
    }

    public override void TestEscapedWildcard()
    {
        CommonQueryParserConfiguration qp = GetParserConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false));
        // TODO not correct!!
        WildcardQuery q = new WildcardQuery(new Term("field", "foo?ba?r"));
        AssertEquals(q, GetQuery("foo\\?ba?r", qp));
    }

    public override void TestAutoGeneratePhraseQueriesOn()
    {
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            SetAutoGeneratePhraseQueries(GetParser(null), true);
            base.TestAutoGeneratePhraseQueriesOn();
        }));
    }

    public override void TestStarParsing()
    {
    }

    public override void TestDefaultOperator()
    {
        StandardQueryParser qp = GetParser(new MockAnalyzer(Random()));
        // make sure OR is the default:
        AssertEquals(StandardQueryConfigHandler.Operator.OR, qp.GetDefaultOperator());
        SetDefaultOperatorAND(qp);
        AssertEquals(StandardQueryConfigHandler.Operator.AND, qp.GetDefaultOperator());
        SetDefaultOperatorOR(qp);
        AssertEquals(StandardQueryConfigHandler.Operator.OR, qp.GetDefaultOperator());
    }

    public override void TestNewFieldQuery()
    {
        /* ordinary behavior, synonyms form uncoordinated boolean query */
        StandardQueryParser dumb = GetParser(new Analyzer1());
        BooleanQuery.Builder expanded = new BooleanQuery.Builder();
        expanded.Add(new TermQuery(new Term("field", "dogs")), BooleanClause.Occur.SHOULD);
        expanded.Add(new TermQuery(new Term("field", "dog")), BooleanClause.Occur.SHOULD);
        AssertEquals(expanded.Build(), dumb.Parse("\"dogs\"", "field"));
        /* even with the phrase operator the behavior is the same */
        AssertEquals(expanded.Build(), dumb.Parse("dogs", "field")); /* custom behavior, the synonyms are expanded, unless you use quote operator */ // TODO test something like "SmartQueryParser()"
    }

    // TODO: Remove this specialization once the flexible standard parser gets multi-word synonym
    // support
    public override void TestQPA()
    {
        base.TestQPA();
        AssertQueryEquals("term phrase term", qpAnalyzer, "term (phrase1 phrase2) term");
        CommonQueryParserConfiguration cqpc = GetParserConfig(qpAnalyzer);
        SetDefaultOperatorAND(cqpc);
        AssertQueryEquals(cqpc, "field", "term phrase term", "+term +(+phrase1 +phrase2) +term");
    }
}
