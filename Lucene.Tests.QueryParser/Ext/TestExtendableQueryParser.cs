using Lucene.Analysis;
using Lucene.Queryparser.Classic;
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

namespace Lucene.Queryparser.Ext;
public class TestExtendableQueryParser : TestQueryParser
{
    private static readonly char[] DELIMITERS = new char[]
    {
        Extensions.DEFAULT_EXTENSION_FIELD_DELIMITER,
        '-',
        '|'
    };
    public override QueryParser GetParser(Analyzer a)
    {
        return GetParser(a, null);
    }

    public virtual QueryParser GetParser(Analyzer a, Extensions extensions)
    {
        if (a == null)
            a = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        QueryParser qp = extensions == null ? new ExtendableQueryParser(GetDefaultField(), a) : new ExtendableQueryParser(GetDefaultField(), a, extensions);
        qp.SetDefaultOperator(QueryParserBase.OR_OPERATOR);
        qp.SetSplitOnWhitespace(splitOnWhitespace);
        return qp;
    }

    public virtual void TestUnescapedExtDelimiter()
    {
        Extensions ext = NewExtensions(':');
        ext.Add("testExt", new ExtensionStub());
        ExtendableQueryParser parser = (ExtendableQueryParser)(GetParser(null, ext));
        ExpectThrows<Classic.ParseException>(typeof(Classic.ParseException), (() =>
        {
            parser.Parse("aField:testExt:\"foo \\& bar\"");
        }));
    }

    public virtual void TestExtFieldUnquoted()
    {
        for (int i = 0; i < DELIMITERS.Length; i++)
        {
            Extensions ext = NewExtensions(DELIMITERS[i]);
            ext.Add("testExt", new ExtensionStub());
            ExtendableQueryParser parser = (ExtendableQueryParser)(GetParser(null, ext));
            string field = ext.BuildExtensionField("testExt", "aField");
            Query query = parser.Parse(String.Format(Locale.ROOT, "%s:foo bar", field));
            AssertTrue("expected instance of BooleanQuery but was " + query.GetType(), query is BooleanQuery);
            BooleanQuery bquery = (BooleanQuery)(query);
            BooleanClause[] clauses = bquery.Clauses().ToArray<BooleanClause[]>();
            AssertEquals(2, clauses.Length);
            BooleanClause booleanClause = clauses[0];
            query = booleanClause.query;
            AssertTrue("expected instance of TermQuery but was " + query.GetType(), query is TermQuery);
            TermQuery tquery = (TermQuery)(query);
            AssertEquals("aField", tquery.GetTerm().Field());
            AssertEquals("foo", tquery.GetTerm().Text());
            booleanClause = clauses[1];
            query = booleanClause.query;
            AssertTrue("expected instance of TermQuery but was " + query.GetType(), query is TermQuery);
            tquery = (TermQuery)(query);
            AssertEquals(GetDefaultField(), tquery.GetTerm().Field());
            AssertEquals("bar", tquery.GetTerm().Text());
        }
    }

    public virtual void TestExtDefaultField()
    {
        for (int i = 0; i < DELIMITERS.Length; i++)
        {
            Extensions ext = NewExtensions(DELIMITERS[i]);
            ext.Add("testExt", new ExtensionStub());
            ExtendableQueryParser parser = (ExtendableQueryParser)(GetParser(null, ext));
            string field = ext.BuildExtensionField("testExt");
            Query parse = parser.Parse(String.Format(Locale.ROOT, "%s:\"foo \\& bar\"", field));
            AssertTrue("expected instance of TermQuery but was " + parse.GetType(), parse is TermQuery);
            TermQuery tquery = (TermQuery)(parse);
            AssertEquals(GetDefaultField(), tquery.GetTerm().Field());
            AssertEquals("foo & bar", tquery.GetTerm().Text());
        }
    }

    public virtual Extensions NewExtensions(char delimiter)
    {
        return new Extensions(delimiter);
    }

    public virtual void TestExtField()
    {
        for (int i = 0; i < DELIMITERS.Length; i++)
        {
            Extensions ext = NewExtensions(DELIMITERS[i]);
            ext.Add("testExt", new ExtensionStub());
            ExtendableQueryParser parser = (ExtendableQueryParser)(GetParser(null, ext));
            string field = ext.BuildExtensionField("testExt", "afield");
            Query parse = parser.Parse(String.Format(Locale.ROOT, "%s:\"foo \\& bar\"", field));
            AssertTrue("expected instance of TermQuery but was " + parse.GetType(), parse is TermQuery);
            TermQuery tquery = (TermQuery)(parse);
            AssertEquals("afield", tquery.GetTerm().Field());
            AssertEquals("foo & bar", tquery.GetTerm().Text());
        }
    }
}