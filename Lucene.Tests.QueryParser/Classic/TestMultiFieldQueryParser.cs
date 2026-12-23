using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Queryparser.Classic;
public class TestMultiFieldQueryParser : LuceneTestCase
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
        AssertStopQueryEquals("stop", "");
        AssertStopQueryEquals("(stop)", "");
        AssertStopQueryEquals("((stop))", "");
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
        TestQueryParser.QPTestAnalyzer a = new TestQueryParser.QPTestAnalyzer();
        MultiFieldQueryParser mfqp = new MultiFieldQueryParser(fields, a);
        Query q = mfqp.Parse(qtxt);
        AssertEquals(expectedRes, q.ToString());
        q = MultiFieldQueryParser.Parse(qtxt, fields, occur, a);
        AssertEquals(expectedRes, q.ToString());
    }

    public virtual void TestSimple()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        MultiFieldQueryParser mfqp = new MultiFieldQueryParser(fields, new MockAnalyzer(Random()));
        Query q = mfqp.Parse("one");
        AssertEquals("b:one t:one", q.ToString());
        q = mfqp.Parse("one two");
        AssertEquals("(b:one t:one) (b:two t:two)", q.ToString());
        q = mfqp.Parse("+one +two");
        AssertEquals("+(b:one t:one) +(b:two t:two)", q.ToString());
        q = mfqp.Parse("+one -two -three");
        AssertEquals("+(b:one t:one) -(b:two t:two) -(b:three t:three)", q.ToString());
        q = mfqp.Parse("one^2 two");
        AssertEquals("(b:one t:one)^2.0 (b:two t:two)", q.ToString());
        q = mfqp.Parse("one~ two");
        AssertEquals("(b:one~2 t:one~2) (b:two t:two)", q.ToString());
        q = mfqp.Parse("one~0.8 two^2");
        AssertEquals("(b:one~0 t:one~0) (b:two t:two)^2.0", q.ToString());
        q = mfqp.Parse("one* two*");
        AssertEquals("(b:one* t:one*) (b:two* t:two*)", q.ToString());
        q = mfqp.Parse("[a TO c] two");
        AssertEquals("(b:[a TO c] t:[a TO c]) (b:two t:two)", q.ToString());
        q = mfqp.Parse("w?ldcard");
        AssertEquals("b:w?ldcard t:w?ldcard", q.ToString());
        q = mfqp.Parse("\"foo bar\"");
        AssertEquals("b:\"foo bar\" t:\"foo bar\"", q.ToString());
        q = mfqp.Parse("\"aa bb cc\" \"dd ee\"");
        AssertEquals("(b:\"aa bb cc\" t:\"aa bb cc\") (b:\"dd ee\" t:\"dd ee\")", q.ToString());
        q = mfqp.Parse("\"foo bar\"~4");
        AssertEquals("b:\"foo bar\"~4 t:\"foo bar\"~4", q.ToString());
        // LUCENE-1213: MultiFieldQueryParser was ignoring slop when phrase had a field.
        q = mfqp.Parse("b:\"foo bar\"~4");
        AssertEquals("b:\"foo bar\"~4", q.ToString());
        // make sure that terms which have a field are not touched:
        q = mfqp.Parse("one f:two");
        AssertEquals("(b:one t:one) f:two", q.ToString());
        // AND mode:
        mfqp.SetDefaultOperator(QueryParserBase.AND_OPERATOR);
        q = mfqp.Parse("one two");
        AssertEquals("+(b:one t:one) +(b:two t:two)", q.ToString());
        q = mfqp.Parse("\"aa bb cc\" \"dd ee\"");
        AssertEquals("+(b:\"aa bb cc\" t:\"aa bb cc\") +(b:\"dd ee\" t:\"dd ee\")", q.ToString());
    }

    public virtual void TestBoostsSimple()
    {
        Dictionary<string, float> boosts = new Dictionary<string, float>();
        boosts.Put("b", 5);
        boosts.Put("t", 10);
        string[] fields = new[]
        {
            "b",
            "t"
        };
        MultiFieldQueryParser mfqp = new MultiFieldQueryParser(fields, new MockAnalyzer(Random()), boosts);
        // Check for simple
        Query q = mfqp.Parse("one");
        AssertEquals("(b:one)^5.0 (t:one)^10.0", q.ToString());
        // Check for AND
        q = mfqp.Parse("one AND two");
        AssertEquals("+((b:one)^5.0 (t:one)^10.0) +((b:two)^5.0 (t:two)^10.0)", q.ToString());
        // Check for OR
        q = mfqp.Parse("one OR two");
        AssertEquals("((b:one)^5.0 (t:one)^10.0) ((b:two)^5.0 (t:two)^10.0)", q.ToString());
        // Check for AND and a field
        q = mfqp.Parse("one AND two AND foo:test");
        AssertEquals("+((b:one)^5.0 (t:one)^10.0) +((b:two)^5.0 (t:two)^10.0) +foo:test", q.ToString());
        // Check boost with slop
        // See https://github.com/apache/lucene/issues/12195
        q = mfqp.Parse("\"one two\"~2");
        AssertEquals("(b:\"one two\"~2)^5.0 (t:\"one two\"~2)^10.0", q.ToString());
        // check boost with fuzzy
        q = mfqp.Parse("one~");
        AssertEquals("(b:one~2)^5.0 (t:one~2)^10.0", q.ToString());
        // check boost with prefix
        q = mfqp.Parse("one*");
        AssertEquals("(b:one*)^5.0 (t:one*)^10.0", q.ToString());
        // check boost with wildcard
        q = mfqp.Parse("o?n*e");
        AssertEquals("(b:o?n*e)^5.0 (t:o?n*e)^10.0", q.ToString());
        // check boost with regex
        q = mfqp.Parse("/[a-z][123]/");
        AssertEquals("(b:/[a-z][123]/)^5.0 (t:/[a-z][123]/)^10.0", q.ToString());
        // check boost with range
        q = mfqp.Parse("[one TO two]");
        AssertEquals("(b:[one TO two])^5.0 (t:[one TO two])^10.0", q.ToString());
        q = mfqp.Parse("one^3 AND two^4");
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
        Query q = MultiFieldQueryParser.Parse(queries, fields, new MockAnalyzer(Random()));
        AssertEquals("b:one t:two", q.ToString());
        string[] queries2 = new[]
        {
            "+one",
            "+two"
        };
        q = MultiFieldQueryParser.Parse(queries2, fields, new MockAnalyzer(Random()));
        AssertEquals("(+b:one) (+t:two)", q.ToString());
        string[] queries3 = new[]
        {
            "one",
            "+two"
        };
        q = MultiFieldQueryParser.Parse(queries3, fields, new MockAnalyzer(Random()));
        AssertEquals("b:one (+t:two)", q.ToString());
        string[] queries4 = new[]
        {
            "one +more",
            "+two"
        };
        q = MultiFieldQueryParser.Parse(queries4, fields, new MockAnalyzer(Random()));
        AssertEquals("(b:one +b:more) (+t:two)", q.ToString());
        string[] queries5 = new[]
        {
            "blah"
        };
        // expected exception, array length differs
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            MultiFieldQueryParser.Parse(queries5, fields, new MockAnalyzer(Random()));
        }));
        // check also with stop words for this static form (qtxts[], fields[]).
        TestQueryParser.QPTestAnalyzer stopA = new TestQueryParser.QPTestAnalyzer();
        string[] queries6 = new[]
        {
            "((+stop))",
            "+((stop))"
        };
        q = MultiFieldQueryParser.Parse(queries6, fields, stopA);
        AssertEquals("", q.ToString());
        string[] queries7 = new[]
        {
            "one ((+stop)) +more",
            "+((stop)) +two"
        };
        q = MultiFieldQueryParser.Parse(queries7, fields, stopA);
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
        Query q = MultiFieldQueryParser.Parse("one", fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+b:one -t:one", q.ToString());
        q = MultiFieldQueryParser.Parse("one two", fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+(b:one b:two) -(t:one t:two)", q.ToString());
        // expected exception, array length differs
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            MultiFieldQueryParser.Parse("blah", fields, flags2, new MockAnalyzer(Random()));
        }));
    }

    public virtual void TestStaticMethod2Old()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        // int[] flags = {MultiFieldQueryParser.REQUIRED_FIELD, MultiFieldQueryParser.PROHIBITED_FIELD};
        BooleanClause.Occur[] flags = new[]
        {
            BooleanClause.Occur.MUST,
            BooleanClause.Occur.MUST_NOT
        };
        Query q = MultiFieldQueryParser.Parse("one", fields, flags, new MockAnalyzer(Random())); // , fields, flags, new MockAnalyzer(random));
        AssertEquals("+b:one -t:one", q.ToString());
        q = MultiFieldQueryParser.Parse("one two", fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+(b:one b:two) -(t:one t:two)", q.ToString());
        // expected exception, array length differs
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            MultiFieldQueryParser.Parse("blah", fields, flags2, new MockAnalyzer(Random()));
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
        Query q = MultiFieldQueryParser.Parse(queries, fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+f1:one -f2:two f3:three", q.ToString());
        // expected exception, array length differs
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            MultiFieldQueryParser.Parse(queries, fields, flags2, new MockAnalyzer(Random()));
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
        Query q = MultiFieldQueryParser.Parse(queries, fields, flags, new MockAnalyzer(Random()));
        AssertEquals("+b:one -t:two", q.ToString());
        // expected exception, array length differs
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BooleanClause.Occur[] flags2 = new[]
            {
                BooleanClause.Occur.MUST
            };
            MultiFieldQueryParser.Parse(queries, fields, flags2, new MockAnalyzer(Random()));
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
        MultiFieldQueryParser parser = new MultiFieldQueryParser(fields, new AnalyzerReturningNull());
        Query q = parser.Parse("bla AND blo");
        AssertEquals("+(f2:bla f3:bla) +(f2:blo f3:blo)", q.ToString());
        // the following queries are not affected as their terms are not analyzed anyway:
        q = parser.Parse("bla*");
        AssertEquals("f1:bla* f2:bla* f3:bla*", q.ToString());
        q = parser.Parse("bla~");
        AssertEquals("f1:bla~2 f2:bla~2 f3:bla~2", q.ToString());
        q = parser.Parse("[a TO c]");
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
        MultiFieldQueryParser mfqp = new MultiFieldQueryParser(new string[] { "body" }, analyzer);
        mfqp.SetDefaultOperator(QueryParser.Operator.AND);
        Query q = mfqp.Parse("the footest");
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

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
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

    public virtual void TestSimpleRegex()
    {
        string[] fields = new string[]
        {
            "a",
            "b"
        };
        MultiFieldQueryParser mfqp = new MultiFieldQueryParser(fields, new MockAnalyzer(Random()));
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new RegexpQuery(new Term("a", "[a-z][123]")), Occur.SHOULD);
        bq.Add(new RegexpQuery(new Term("b", "[a-z][123]")), Occur.SHOULD);
        AssertEquals(bq.Build(), mfqp.Parse("/[a-z][123]/"));
    }

    /// <summary>
    /// whitespace+lowercase analyzer with synonyms (dogs,dog) and (guinea pig,cavy)
    /// </summary>
    private class MockSynonymAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new MockSynonymFilter(tokenizer));
        }
    }

    public virtual void TestSynonyms()
    {
        string[] fields = new[]
        {
            "b",
            "t"
        };
        MultiFieldQueryParser parser = new MultiFieldQueryParser(fields, new MockSynonymAnalyzer());
        Query q = parser.Parse("dogs");
        AssertEquals("Synonym(b:dog b:dogs) Synonym(t:dog t:dogs)", q.ToString());
        q = parser.Parse("guinea pig");
        AssertFalse(parser.GetSplitOnWhitespace());
        AssertEquals("((+b:guinea +b:pig) b:cavy) ((+t:guinea +t:pig) t:cavy)", q.ToString());
        parser.SetSplitOnWhitespace(true);
        q = parser.Parse("guinea pig");
        AssertEquals("(b:guinea t:guinea) (b:pig t:pig)", q.ToString());
    }

    /// <summary>
    /// When several terms reach a single GetFieldQuery(null, text, quoted) call because the analyzer
    /// alone splits the text into more than one token (no real whitespace at the grammar level), the
    /// default operator must still be honored between those term positions, per this class's own
    /// javadoc ("all the query's terms must appear" under AND_OPERATOR). Uses MockAnalyzer with
    /// MockTokenizer.SIMPLE (splits on any non-letter character, including '-').
    /// </summary>
    public virtual void TestDefaultOperatorAppliesAcrossAnalyzerSplitTermPositions()
    {
        MultiFieldQueryParser parser = new MultiFieldQueryParser(new string[] { "field1", "field2" }, new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true));
        // No real whitespace at the grammar level: the escaped colon keeps this as one grammar
        // TERM token; ClassicAnalyzer splits it into two analyzed terms.
        string queryText = QueryParser.Escape("foo-bar");
        parser.SetDefaultOperator(QueryParserBase.OR_OPERATOR);
        AssertEquals("(field1:foo field2:foo) (field1:bar field2:bar)", parser.Parse(queryText).ToString());
        parser.SetDefaultOperator(QueryParserBase.AND_OPERATOR);
        AssertEquals("+(field1:foo field2:foo) +(field1:bar field2:bar)", parser.Parse(queryText).ToString());
    }

    /// <summary>
    /// Same scenario with a per-field boost, to confirm the boost survives inside each group.
    /// </summary>
    public virtual void TestDefaultOperatorAppliesAcrossAnalyzerSplitTermPositionsWithBoost()
    {
        MultiFieldQueryParser parser = new MultiFieldQueryParser(new string[] { "field1", "field2" }, new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true), new Dictionary<string, float> { { "field1", 2.0F } });
        string queryText = QueryParser.Escape("foo-bar");
        parser.SetDefaultOperator(QueryParserBase.AND_OPERATOR);
        AssertEquals("+((field1:foo)^2.0 field2:foo) +((field1:bar)^2.0 field2:bar)", parser.Parse(queryText).ToString());
    }

    public virtual void TestDefaultOperatorAppliesStopwordNextToTerm()
    {
        MultiFieldQueryParser parser = new MultiFieldQueryParser(new string[] { "field1", "field2" }, new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true, MockTokenFilter.ENGLISH_STOPSET));
        parser.SetDefaultOperator(QueryParserBase.AND_OPERATOR);
        string expected = "+(field1:foo field2:foo) +(field1:bar field2:bar)";
        // Baseline
        AssertEquals(expected, parser.Parse("+foo bar").ToString());
        // The issue: "the" is dropped by the analyzer, so "bar the" reaches GetFieldQuery as one chunk
        // that analyzes to a single term, hence in getMultiFieldQuery maxTerms = 1 and we are back
        // to addMultiTermClauses issue where default operator is ignored
        AssertEquals(expected, parser.Parse("+foo bar the").ToString());
    }
}