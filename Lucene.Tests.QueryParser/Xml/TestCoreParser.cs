using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Org.Xml.Sax;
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

namespace Lucene.Queryparser.Xml;

public class TestCoreParser : LuceneTestCase
{
    private static readonly string defaultField = "contents";
    private static Analyzer analyzer;
    private static CoreParser coreParser;
    private static CoreParserTestIndexData indexData;
    protected virtual Analyzer NewAnalyzer()
    {
        // TODO: rewrite test (this needs to set QueryParser.enablePositionIncrements, too, for work
        // with CURRENT):
        return new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true, MockTokenFilter.ENGLISH_STOPSET);
    }

    protected virtual CoreParser NewCoreParser(string defaultField, Analyzer analyzer)
    {
        return new CoreParser(defaultField, analyzer);
    }

    [AfterClass]
    public static void AfterClass()
    {
        if (indexData != null)
        {
            indexData.Dispose();
            indexData = null;
        }

        coreParser = null;
        analyzer = null;
    }

    public virtual void TestTermQueryXML()
    {
        Query q = Parse("TermQuery.xml");
        DumpResults("TermQuery", q, 5);
    }

    public virtual void Test_DOCTYPE_TermQueryXML()
    {
        SAXException saxe = LuceneTestCase.ExpectThrows(typeof(ParserException), typeof(SAXException), (() => Parse("DOCTYPE_TermQuery.xml")));
        AssertTrue(saxe.GetMessage().StartsWith("External Entity resolving unsupported:"));
    }

    public virtual void Test_ENTITY_TermQueryXML()
    {
        SAXException saxe = LuceneTestCase.ExpectThrows(typeof(ParserException), typeof(SAXException), (() => Parse("ENTITY_TermQuery.xml")));
        AssertTrue(saxe.GetMessage().StartsWith("External Entity resolving unsupported:"));
    }

    public virtual void TestTermQueryEmptyXML()
    {
        ParseShouldFail("TermQueryEmpty.xml", "TermQuery has no text");
    }

    public virtual void TestTermsQueryXML()
    {
        Query q = Parse("TermsQuery.xml");
        DumpResults("TermsQuery", q, 5);
    }

    public virtual void TestBooleanQueryXML()
    {
        Query q = Parse("BooleanQuery.xml");
        DumpResults("BooleanQuery", q, 5);
    }

    public virtual void TestDisjunctionMaxQueryXML()
    {
        Query q = Parse("DisjunctionMaxQuery.xml");
        Query expected = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term("a", "merger")), new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term("b", "verger"))), 0.3F)), 0.0F);
        AssertEquals(expected, q);
    }

    public virtual void TestRangeQueryXML()
    {
        Query q = Parse("RangeQuery.xml");
        DumpResults("RangeQuery", q, 5);
    }

    public virtual void TestUserQueryXML()
    {
        Query q = Parse("UserInputQuery.xml");
        DumpResults("UserInput with Filter", q, 5);
    }

    public virtual void TestCustomFieldUserQueryXML()
    {
        Query q = Parse("UserInputQueryCustomField.xml");
        long h = Searcher().Search(q, 1000).totalHits.Value();
        AssertEquals("UserInputQueryCustomField should produce 0 result ", 0, h);
    }

    public virtual void TestBoostingTermQueryXML()
    {
        Query q = Parse("BoostingTermQuery.xml");
        DumpResults("BoostingTermQuery", q, 5);
    }

    public virtual void TestSpanTermXML()
    {
        Query q = Parse("SpanQuery.xml");
        DumpResults("Span Query", q, 5);
        SpanQuery sq = ParseAsSpan("SpanQuery.xml");
        DumpResults("Span Query", sq, 5);
        AssertEquals(q, sq);
    }

    public virtual void TestSpanPositionRangeQueryXML()
    {
        Query q = Parse("SpanPositionRangeQuery.xml");
        long h = Searcher().Search(q, 10).totalHits.Value();
        AssertEquals("SpanPositionRangeQuery should produce 2 result ", 2, h);
        SpanQuery sq = ParseAsSpan("SpanPositionRangeQuery.xml");
        DumpResults("SpanPositionRangeQuery", sq, 5);
        AssertEquals(q, sq);
    }

    public virtual void TestSpanNearQueryWithoutSlopXML()
    {
        // expected NumberFormatException from empty "slop" string
        AssertThrows(typeof(NumberFormatException), (() => Parse("SpanNearQueryWithoutSlop.xml")));
        AssertThrows(typeof(NumberFormatException), (() => ParseAsSpan("SpanNearQueryWithoutSlop.xml")));
    }

    public virtual void TestConstantScoreQueryXML()
    {
        Query q = Parse("ConstantScoreQuery.xml");
        DumpResults("ConstantScoreQuery", q, 5);
    }

    public virtual void TestMatchAllDocsPlusFilterXML()
    {
        Query q = Parse("MatchAllDocsQuery.xml");
        DumpResults("MatchAllDocsQuery with range filter", q, 5);
    }

    public virtual void TestNestedBooleanQuery()
    {
        Query q = Parse("NestedBooleanQuery.xml");
        DumpResults("Nested Boolean query", q, 5);
    }

    public virtual void TestPointRangeQuery()
    {
        Query q = Parse("PointRangeQuery.xml");
        DumpResults("PointRangeQuery", q, 5);
    }

    public virtual void TestPointRangeQueryWithoutLowerTerm()
    {
        Query q = Parse("PointRangeQueryWithoutLowerTerm.xml");
        DumpResults("PointRangeQueryWithoutLowerTerm", q, 5);
    }

    public virtual void TestPointRangeQueryWithoutUpperTerm()
    {
        Query q = Parse("PointRangeQueryWithoutUpperTerm.xml");
        DumpResults("PointRangeQueryWithoutUpperTerm", q, 5);
    }

    public virtual void TestPointRangeQueryWithoutRange()
    {
        Query q = Parse("PointRangeQueryWithoutRange.xml");
        DumpResults("PointRangeQueryWithoutRange", q, 5);
    }

    public virtual void TestSpanBoosts()
    {
        string topLevel = "<SpanTerm fieldName=\"field\" boost=\"2\">value</SpanTerm>";
        using (System.IO.MemoryStream @is = new System.IO.MemoryStream(topLevel.GetBytes(StandardCharsets.UTF_8)))
        {
            Query actual = CoreParser().Parse(@is);
            Query expected = new BoostQuery(new SpanTermQuery(new Term("field", "value")), 2);
            AssertEquals(expected, actual);
        }

        string nested = "<SpanNear fieldName=\"field\" boost=\"2\" slop=\"8\" inOrder=\"false\">" + " <SpanTerm boost=\"4\">value1</SpanTerm>" + " <SpanTerm>value2</SpanTerm>" + "</SpanNear>";
        using (System.IO.MemoryStream @is = new System.IO.MemoryStream(nested.GetBytes(StandardCharsets.UTF_8)))
        {
            Query actual = CoreParser().Parse(@is);
            Query expected = new BoostQuery(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("field", "value1")), new SpanTermQuery(new Term("field", "value2")) }, 8, false), 2);
            AssertEquals(expected, actual);
        }
    }

    protected virtual string DefaultField()
    {
        return defaultField;
    }

    protected virtual Analyzer Analyzer()
    {
        if (analyzer == null)
        {
            analyzer = NewAnalyzer();
        }

        return analyzer;
    }

    protected virtual CoreParser CoreParser()
    {
        if (coreParser == null)
        {
            coreParser = NewCoreParser(defaultField, Analyzer());
        }

        return coreParser;
    }

    private CoreParserTestIndexData IndexData()
    {
        if (indexData == null)
        {
            try
            {
                indexData = new CoreParserTestIndexData(Analyzer());
            }
            catch (Exception e)
            {
                Fail("caught Exception " + e);
            }
        }

        return indexData;
    }

    protected virtual IndexReader Reader()
    {
        return IndexData().reader;
    }

    protected virtual IndexSearcher Searcher()
    {
        return IndexData().searcher;
    }

    protected virtual void ParseShouldFail(string xmlFileName, string expectedParserExceptionMessage)
    {
        Query q = null;
        ParserException pe = null;
        try
        {
            q = Parse(xmlFileName);
        }
        catch (ParserException e)
        {
            pe = e;
        }

        AssertNull("for " + xmlFileName + " unexpectedly got " + q, q);
        AssertNotNull("expected a ParserException for " + xmlFileName, pe);
        AssertEquals("expected different ParserException for " + xmlFileName, expectedParserExceptionMessage, pe.GetMessage());
    }

    protected virtual Query Parse(string xmlFileName)
    {
        return ImplParse(xmlFileName, false);
    }

    protected virtual SpanQuery ParseAsSpan(string xmlFileName)
    {
        return (SpanQuery)(ImplParse(xmlFileName, true));
    }

    private Query ImplParse(string xmlFileName, bool span)
    {
        using (System.IO.Stream xmlStream = typeof(TestCoreParser).GetResourceAsStream(xmlFileName))
        {
            AssertNotNull("Test XML file " + xmlFileName + " cannot be found", xmlStream);
            if (span)
            {
                return CoreParser().ParseAsSpanQuery(xmlStream);
            }
            else
            {
                return CoreParser().Parse(xmlStream);
            }
        }
    }

    protected virtual Query Rewrite(Query q)
    {
        return q.Rewrite(Searcher());
    }

    protected virtual void DumpResults(string qType, Query q, int numDocs)
    {
        if (VERBOSE)
        {
            System.@out.Println("TEST: qType=" + qType + " numDocs=" + numDocs + " " + q.GetType().GetCanonicalName() + " query=" + q);
        }

        IndexSearcher searcher = Searcher();
        TopDocs hits = searcher.Search(q, numDocs);
        bool producedResults = (hits.totalHits.Value() > 0);
        if (!producedResults)
        {
            System.@out.Println("TEST: qType=" + qType + " numDocs=" + numDocs + " " + q.GetType().GetCanonicalName() + " query=" + q);
        }

        if (VERBOSE)
        {
            ScoreDoc[] scoreDocs = hits.scoreDocs;
            StoredFields storedFields = searcher.StoredFields();
            for (int i = 0; i < Math.Min(numDocs, hits.totalHits.Value()); i++)
            {
                Lucene.Document.Document ldoc = storedFields.Document(scoreDocs[i].doc);
                System.@out.Println("[" + ldoc["date"] + "]" + ldoc["contents"]);
            }

            System.@out.Println();
        }

        AssertTrue(qType + " produced no results", producedResults);
    }
}
