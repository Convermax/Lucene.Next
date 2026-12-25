using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Standard;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using Lucene.Search;
using Lucene.Tests.Util;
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

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

public class TestAbstractRangeQueryNode : LuceneTestCase
{
    private static readonly IEscapeQuerySyntax escaper = new EscapeQuerySyntaxImpl();
    private static readonly StandardQueryParser parser = new StandardQueryParser();
    /* GITHUB#7865 bug in toQueryString() */
    public virtual void TestTermRangeQueryNode()
    {
        FieldQueryNode lower = new FieldQueryNode("FIELD", "aaa", 0, 0);
        FieldQueryNode upper = new FieldQueryNode("FIELD", "zzz", 0, 0);
        TermRangeQueryNode origNode = new TermRangeQueryNode(lower, upper, true, true);
        CharSequence queryString = origNode.ToQueryString(escaper);
        new FieldQueryNode("FIELD", "(literal parens)", 0, 0).GetTermEscaped(escaper);
        // query string should have expected format and parse into a valid query
        AssertThat(queryString, Is("FIELD:[aaa TO zzz]"));
        Query parsedQuery = parser.Parse(queryString.ToString(), "");
        AssertThat(parsedQuery.ToString(), Is(queryString));
    }

    /* GITHUB#7865 bug in toQueryString() */
    public virtual void TestPointRangeQueryNode()
    {
        NumberFormat format = NumberFormat.GetIntegerInstance(Locale.Root);
        PointQueryNode lower = new PointQueryNode("FIELD", 1, format);
        PointQueryNode upper = new PointQueryNode("FIELD", 999, format);
        PointRangeQueryNode origNode = new PointRangeQueryNode(lower, upper, true, true, new PointsConfig(format, typeof(int)));
        CharSequence queryString = origNode.ToQueryString(escaper);
        // query string should have expected format and parse into a valid query
        AssertThat(queryString, Is("FIELD:[1 TO 999]"));
        Query parsedQuery = parser.Parse(queryString.ToString(), "");
        AssertThat(parsedQuery.ToString(), Is(queryString));
    }
}
