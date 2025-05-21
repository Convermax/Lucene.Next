using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestPrefixInBooleanQuery : LuceneTestCase
{
    private static readonly string FIELD = "name";
    private static Org.Apache.Lucene.Store.Directory directory;
    private static IndexReader reader;
    private static IndexSearcher searcher;
    public static void BeforeClass()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewStringField(FIELD, "meaninglessnames", Field.Store.NO);
        doc.Add(field);
        for (int i = 0; i < 5137; ++i)
        {
            writer.AddDocument(doc);
        }

        field.SetStringValue("tangfulin");
        writer.AddDocument(doc);
        field.SetStringValue("meaninglessnames");
        for (int i = 5138; i < 11377; ++i)
        {
            writer.AddDocument(doc);
        }

        field.SetStringValue("tangfulin");
        writer.AddDocument(doc);
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public static void AfterClass()
    {
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    public virtual void TestPrefixQuery()
    {
        Query query = new PrefixQuery(new Term(FIELD, "tang"));
        AssertEquals("Number of matched documents", 2, searcher.Search(query, 1000).totalHits.Value());
    }

    public virtual void TestTermQuery()
    {
        Query query = new TermQuery(new Term(FIELD, "tangfulin"));
        AssertEquals("Number of matched documents", 2, searcher.Search(query, 1000).totalHits.Value());
    }

    public virtual void TestTermBooleanQuery()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "tangfulin")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(FIELD, "notexistnames")), BooleanClause.Occur.SHOULD);
        AssertEquals("Number of matched documents", 2, searcher.Search(query.Build(), 1000).totalHits.Value());
    }

    public virtual void TestPrefixBooleanQuery()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new PrefixQuery(new Term(FIELD, "tang")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(FIELD, "notexistnames")), BooleanClause.Occur.SHOULD);
        AssertEquals("Number of matched documents", 2, searcher.Search(query.Build(), 1000).totalHits.Value());
    }
}