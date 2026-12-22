using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Spans;
public class TestSpanWithinQuery : LuceneTestCase
{
    protected static IndexSearcher searcher;
    protected static Lucene.Store.Directory directory;
    protected static IndexReader reader;
    [BeforeClass]
    public static void BeforeClass()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        AddDoc(writer, "one two three four five");
        AddDoc(writer, "one two three four five six");
        AddDoc(writer, "one three five seven nine");
        AddDoc(writer, "two four six eight ten");
        AddDoc(writer, "one three five seven ten");
        AddDoc(writer, "one four seven eight nine");
        AddDoc(writer, "two one three five seven");
        AddDoc(writer, "three five seven nine ten");
        AddDoc(writer, "ten eight six four two");
        AddDoc(writer, "one two two three four");
        AddDoc(writer, "two four six six eight");
        AddDoc(writer, "one three five five seven");
        AddDoc(writer, "one two three four five six seven");
        AddDoc(writer, "ten nine eight seven six five four");
        AddDoc(writer, "one three five seven nine ten eight");
        AddDoc(writer, "two four six eight ten nine seven");
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
        directory.Dispose();
    }

    private static void AddDoc(RandomIndexWriter writer, string content)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", content, Field.Store.YES));
        writer.AddDocument(doc);
    }

    protected virtual void Check(SpanQuery q, int[] docs)
    {
        CheckHits.CheckHitCollector(Random(), q, null, searcher, docs);
    }

    public virtual void TestHashcodeEquals()
    {
        SpanQuery q1 = SpanQuery("field", "one", "two");
        SpanQuery q2 = SpanQuery("field", "one", "three");
        SpanQuery q3 = SpanQuery("field", "one", "two");
        SpanQuery q4 = SpanQuery("field", "one", "four");
        SpanWithinQuery query1 = new SpanWithinQuery(q1, q2);
        SpanWithinQuery query2 = new SpanWithinQuery(q3, q4);
        QueryUtils.Check(query1);
        QueryUtils.Check(query2);
        QueryUtils.CheckUnequal(query1, query2);
    }

    public virtual void TestBasicWithin()
    {
        SpanQuery big = SpanQuery("field", "one", "five");
        SpanQuery little = SpanQuery("field", "two", "three");
        SpanWithinQuery query = new SpanWithinQuery(big, little);
        int[] expectedDocs = new int[]
        {
            0,
            1,
            12
        };
        Check(query, expectedDocs);
    }

    public virtual void TestNoMatches()
    {
        SpanQuery big = SpanQuery("field", "ten", "one");
        SpanQuery little = SpanQuery("field", "two", "three");
        SpanWithinQuery query = new SpanWithinQuery(big, little);
        int[] expectedDocs = new int[]
        {
        };
        Check(query, expectedDocs);
    }

    public virtual void TestDifferentFieldsThrowsIllegalArgumentException()
    {
        SpanQuery big = new SpanTermQuery(new Term("field1", "one"));
        SpanQuery little = new SpanTermQuery(new Term("field2", "two"));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new SpanWithinQuery(big, little);
        }));
    }

    public virtual void TestToString()
    {
        SpanQuery big = SpanQuery("field", "one", "four");
        SpanQuery little = SpanQuery("field", "two", "three");
        SpanWithinQuery query = new SpanWithinQuery(big, little);
        string queryString = query.ToString("field");
        AssertTrue(queryString.Contains("SpanWithin"));
        AssertTrue(queryString.Contains("one"));
        AssertTrue(queryString.Contains("two"));
        AssertTrue(queryString.Contains("three"));
        AssertTrue(queryString.Contains("four"));
    }

    public virtual void TestBasicNear()
    {
        SpanQuery big = SpanNearQuery("field", new string[] { "one", "two", "three", "four" });
        SpanQuery little = SpanNearQuery("field", new string[] { "two", "three" });
        SpanWithinQuery query = new SpanWithinQuery(big, little);
        int[] expectedDocs = new int[]
        {
            0,
            1,
            9,
            12
        };
        CheckHits.CheckHitCollector(Random(), query, null, searcher, expectedDocs);
    }

    public virtual void TestDescendingSequence()
    {
        SpanQuery big = SpanNearQuery("field", new string[] { "ten", "nine", "eight" });
        SpanQuery little = SpanNearQuery("field", new string[] { "nine", "eight" });
        SpanWithinQuery query = new SpanWithinQuery(big, little);
        int[] expectedDocs = new int[]
        {
            13
        };
        CheckHits.CheckHitCollector(Random(), query, null, searcher, expectedDocs);
    }

    private SpanNearQuery SpanQuery(string field, string term1, string term2)
    {
        SpanTermQuery t1 = new SpanTermQuery(new Term(field, term1));
        SpanTermQuery t2 = new SpanTermQuery(new Term(field, term2));
        return new SpanNearQuery(new SpanQuery[] { t1, t2 }, 5, true);
    }

    private SpanNearQuery SpanNearQuery(string field, string[] terms)
    {
        SpanQuery[] clauses = new SpanQuery[terms.Length];
        for (int i = 0; i < terms.Length; i++)
        {
            clauses[i] = new SpanTermQuery(new Term(field, terms[i]));
        }

        return new SpanNearQuery(clauses, 5, true);
    }
}