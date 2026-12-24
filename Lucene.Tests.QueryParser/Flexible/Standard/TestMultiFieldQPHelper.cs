using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Standard.Config;
using Lucene.Search;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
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

public class TestMultiFieldQPHelper : LuceneTestCase
{
    /// <summary>
    /// test stop words parsing for both the non static form, and for the corresponding static form
    /// (qtxt, fields[]).
    /// </summary>
    public virtual void TestStopwordsParsing()
    {
        AssertStopQueryEquals("one", "b:one t:one");
        AssertStopQueryEquals("one stop", "b:one t:one");
        AssertStopQueryEquals("one (stop)", "b:one t:one");
        AssertStopQueryEquals("one ((stop))", "b:one t:one");
        AssertStopQueryIsMatchNoDocsQuery("stop");
        AssertStopQueryIsMatchNoDocsQuery("(stop)");
        AssertStopQueryIsMatchNoDocsQuery("((stop))");
    }

    // verify parsing of query using a stopping analyzer
    private void AssertStopQueryIsMatchNoDocsQuery(string qtxt)
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        TestQPHelper.QPTestAnalyzer a = new TestQPHelper.QPTestAnalyzer();
        StandardQueryParser mfqp = new StandardQueryParser();
        mfqp.SetMultiFields(fields);
        mfqp.SetAnalyzer(a);
        Query q = mfqp.Parse(qtxt, null);
        AssertTrue(q is MatchNoDocsQuery);
    }

    // verify parsing of query using a stopping analyzer
    private void AssertStopQueryEquals(string qtxt, string expectedRes)
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        Lucene.Search.BooleanClause.Occur[] occur = new[]
        {
            Occur.SHOULD,
            Occur.SHOULD
        };
        TestQPHelper.QPTestAnalyzer a = new TestQPHelper.QPTestAnalyzer();
        StandardQueryParser mfqp = new StandardQueryParser();
        mfqp.SetMultiFields(fields);
        mfqp.SetAnalyzer(a);
        Query q = mfqp.Parse(qtxt, null);
        AssertEquals(expectedRes, q.ToString().Trim());
        q = QueryParserUtil.Parse(qtxt, fields, occur, a);
        AssertEquals(expectedRes, q.ToString().Trim());
    }

    public virtual void TestSimple()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        StandardQueryParser mfqp = new StandardQueryParser();
        mfqp.SetMultiFields(fields);
        mfqp.SetAnalyzer(new MockAnalyzer(Random()));
        Query q = mfqp.Parse("one", null);
        AssertEquals("b:one t:one", q.ToString());
        q = mfqp.Parse("one two", null);
        AssertEquals("(b:one t:one) (b:two t:two)", q.ToString());
        q = mfqp.Parse("+one +two", null);
        AssertEquals("+(b:one t:one) +(b:two t:two)", q.ToString());
        q = mfqp.Parse("+one -two -three", null);
        AssertEquals("+(b:one t:one) -(b:two t:two) -(b:three t:three)", q.ToString());
        q = mfqp.Parse("one^2 two", null);
        AssertEquals("(b:one t:one)^2.0 (b:two t:two)", q.ToString());
        q = mfqp.Parse("one~ two", null);
        AssertEquals("(b:one~2 t:one~2) (b:two t:two)", q.ToString());
        q = mfqp.Parse("one~0.8 two^2", null);
        AssertEquals("(b:one~0 t:one~0) (b:two t:two)^2.0", q.ToString());
        q = mfqp.Parse("one* two*", null);
        AssertEquals("(b:one* t:one*) (b:two* t:two*)", q.ToString());
        q = mfqp.Parse("[a TO c] two", null);
        AssertEquals("(b:[a TO c] t:[a TO c]) (b:two t:two)", q.ToString());
        q = mfqp.Parse("w?ldcard", null);
        AssertEquals("b:w?ldcard t:w?ldcard", q.ToString());
        q = mfqp.Parse("\"foo bar\"", null);
        AssertEquals("b:\"foo bar\" t:\"foo bar\"", q.ToString());
        q = mfqp.Parse("\"aa bb cc\" \"dd ee\"", null);
        AssertEquals("(b:\"aa bb cc\" t:\"aa bb cc\") (b:\"dd ee\" t:\"dd ee\")", q.ToString());
        q = mfqp.Parse("\"foo bar\"~4", null);
        AssertEquals("b:\"foo bar\"~4 t:\"foo bar\"~4", q.ToString());
        // LUCENE-1213: QueryParser was ignoring slop when phrase
        // had a field.
        q = mfqp.Parse("b:\"foo bar\"~4", null);
        AssertEquals("b:\"foo bar\"~4", q.ToString());
        // make sure that terms which have a field are not touched:
        q = mfqp.Parse("one f:two", null);
        AssertEquals("(b:one t:one) f:two", q.ToString());
        // AND mode:
        mfqp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        q = mfqp.Parse("one two", null);
        AssertEquals("+(b:one t:one) +(b:two t:two)", q.ToString());
        q = mfqp.Parse("\"aa bb cc\" \"dd ee\"", null);
        AssertEquals("+(b:\"aa bb cc\" t:\"aa bb cc\") +(b:\"dd ee\" t:\"dd ee\")", q.ToString());
    }

    public virtual void TestBoostsSimple()
    {
        Dictionary<string, float> boosts = new Dictionary();
        boosts.Put("b", Float.ValueOf(5));
        boosts.Put("t", Float.ValueOf(10));
        string[] fields = new[]
        {
            "b",
            "t"
        };
        StandardQueryParser mfqp = new StandardQueryParser();
        mfqp.SetMultiFields(fields);
        mfqp.SetFieldsBoost(boosts);
        mfqp.SetAnalyzer(new MockAnalyzer(Random()));
        // Check for simple
        Query q = mfqp.Parse("one", null);
        AssertEquals("(b:one)^5.0 (t:one)^10.0", q.ToString());
        // Check for AND
        q = mfqp.Parse("one AND two", null);
        AssertEquals("+((b:one)^5.0 (t:one)^10.0) +((b:two)^5.0 (t:two)^10.0)", q.ToString());
        // Check for OR
        q = mfqp.Parse("one OR two", null);
        AssertEquals("((b:one)^5.0 (t:one)^10.0) ((b:two)^5.0 (t:two)^10.0)", q.ToString());
        // Check for AND and a field
        q = mfqp.Parse("one AND two AND foo:test", null);
        AssertEquals("+((b:one)^5.0 (t:one)^10.0) +((b:two)^5.0 (t:two)^10.0) +foo:test", q.ToString());
        q = mfqp.Parse("one^3 AND two^4", null);
        AssertEquals("+((b:one)^5.0 (t:one)^10.0)^3.0 +((b:two)^5.0 (t:two)^10.0)^4.0", q.ToString());
    }

    public virtual void TestStaticMethod1()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        string[] queries = new[]
        {
            "one",
            "two"
        };
        Query q = QueryParserUtil.Parse(queries, fields, new MockAnalyzer(Random()));
        AssertEquals("b:one t:two", q.ToString());
        string[] queries2 = new[]
        {
            "+one",
            "+two"
        };
        q = QueryParserUtil.Parse(queries2, fields, new MockAnalyzer(Random()));
        AssertEquals("b:one t:two", q.ToString());
        string[] queries3 = new[]
        {
            "one",
            "+two"
        };
        q = QueryParserUtil.Parse(queries3, fields, new MockAnalyzer(Random()));
        AssertEquals("b:one t:two", q.ToString());
        string[] queries4 = new[]
        {
            "one +more",
            "+two"
        };
        q = QueryParserUtil.Parse(queries4, fields, new MockAnalyzer(Random()));
        AssertEquals("(b:one +b:more) t:two", q.ToString());
        string[] queries5 = new[]
        {
            "blah"
        };
        // expected exception, array length differs
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            QueryParserUtil.Parse(queries5, fields, new MockAnalyzer(Random()));
        }));
        // check also with stop words for this static form (qtxts[], fields[]).
        TestQPHelper.QPTestAnalyzer stopA = new TestQPHelper.QPTestAnalyzer();
        string[] queries6 = new[]
        {
            "((+stop))",
            "+((stop))"
        };
        q = QueryParserUtil.Parse(queries6, fields, stopA);
        AssertEquals("MatchNoDocsQuery(\"\") MatchNoDocsQuery(\"\")", q.ToString());
        string[] queries7 = new[]
        {
            "one ((+stop)) +more",
            "+((stop)) +two"
        };
        q = QueryParserUtil.Parse(queries7, fields, stopA);
        AssertEquals("(b:one +b:more) (+t:two)", q.ToString());
    }

    public virtual void TestStaticMethod2()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        BooleanClause.Occur[] flags = new[]
        {
            BooleanClause.Occur.MUST,
            BooleanClause.Occur.MUST_NOT
        };
        Query q = QueryParserUtil.Parse("one", fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+b:one -t:one", q.ToString());
        q = QueryParserUtil.Parse("one two", fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+(b:one b:two) -(t:one t:two)", q.ToString());
        // expected exception, array length differs
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            QueryParserUtil.Parse("blah", fields, flags2, new MockAnalyzer(Random()));
        }));
    }

    public virtual void TestStaticMethod2Old()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        BooleanClause.Occur[] flags = new[]
        {
            BooleanClause.Occur.MUST,
            BooleanClause.Occur.MUST_NOT
        };
        StandardQueryParser parser = new StandardQueryParser();
        parser.SetMultiFields(fields);
        parser.SetAnalyzer(new MockAnalyzer(Random()));
        Query q = QueryParserUtil.Parse("one", fields, flags, new MockAnalyzer(Random())); // , fields, flags, new
        // MockAnalyzer());
        AssertEquals("+b:one -t:one", q.ToString());
        q = QueryParserUtil.Parse("one two", fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+(b:one b:two) -(t:one t:two)", q.ToString());
        // expected exception, array length differs
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            QueryParserUtil.Parse("blah", fields, flags2, new MockAnalyzer(Random()));
        }));
    }

    public virtual void TestStaticMethod3()
    {
        string[] queries = new[]
        {
            "one",
            "two",
            "three"
        };
        string[] fields = new[]
        {
            "f1",
            "f2",
            "f3"
        };
        BooleanClause.Occur[] flags = new[]
        {
            BooleanClause.Occur.MUST,
            BooleanClause.Occur.MUST_NOT,
            BooleanClause.Occur.SHOULD
        };
        Query q = QueryParserUtil.Parse(queries, fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+f1:one -f2:two f3:three", q.ToString());
        // expected exception, array length differs
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            QueryParserUtil.Parse(queries, fields, flags2, new MockAnalyzer(Random()));
        }));
    }

    public virtual void TestStaticMethod3Old()
    {
        string[] queries = new[]
        {
            "one",
            "two"
        };
        string[] fields = new[]
        {
            "b",
            "t"
        };
        BooleanClause.Occur[] flags = new[]
        {
            BooleanClause.Occur.MUST,
            BooleanClause.Occur.MUST_NOT
        };
        Query q = QueryParserUtil.Parse(queries, fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+b:one -t:two", q.ToString());
        // expected exception, array length differs
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            QueryParserUtil.Parse(queries, fields, flags2, new MockAnalyzer(Random()));
        }));
    }

    public virtual void TestAnalyzerReturningNull()
    {
        string[] fields = new string[]
        {
            "f1",
            "f2",
            "f3"
        };
        StandardQueryParser parser = new StandardQueryParser();
        parser.SetMultiFields(fields);
        parser.SetAnalyzer(new AnalyzerReturningNull());
        Query q = parser.Parse("bla AND blo", null);
        AssertEquals("+(f2:bla f3:bla) +(f2:blo f3:blo)", q.ToString());
        // the following queries are not affected as their terms are not
        // analyzed anyway:
        q = parser.Parse("bla*", null);
        AssertEquals("f1:bla* f2:bla* f3:bla*", q.ToString());
        q = parser.Parse("bla~", null);
        AssertEquals("f1:bla~2 f2:bla~2 f3:bla~2", q.ToString());
        q = parser.Parse("[a TO c]", null);
        AssertEquals("f1:[a TO c] f2:[a TO c] f3:[a TO c]", q.ToString());
    }

    public virtual void TestStopWordSearching()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory ramDir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(ramDir, NewIndexWriterConfig(analyzer));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("body", "blah the footest blah", Field.Store.NO));
        iw.AddDocument(doc);
        iw.Dispose();
        StandardQueryParser mfqp = new StandardQueryParser();
        mfqp.SetMultiFields(new string[] { "body" });
        mfqp.SetAnalyzer(analyzer);
        mfqp.SetDefaultOperator(StandardQueryConfigHandler.Operator.AND);
        Query q = mfqp.Parse("the footest", null);
        IndexReader ir = DirectoryReader.Open(ramDir);
        IndexSearcher @is = NewSearcher(ir);
        ScoreDoc[] hits = @is.Search(q, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        ir.Dispose();
        ramDir.Dispose();
    }

    /// <summary>
    /// Return no tokens for field "f1".
    /// </summary>
    private class AnalyzerReturningNull : Analyzer
    {
        internal MockAnalyzer stdAnalyzer = new MockAnalyzer(Random());
        public AnalyzerReturningNull() : base(PER_FIELD_REUSE_STRATEGY)
        {
        }

        protected override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            if ("f1".Equals(fieldName))
            {
                // we don't use the reader, so close it:
                IOUtils.CloseWhileHandlingException(reader);
                // return empty reader, so MockTokenizer returns no tokens:
                return new System.IO.StringReader("");
            }
            else
            {
                return base.InitReader(fieldName, reader);
            }
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return stdAnalyzer.CreateComponents(fieldName);
        }
    }
}
