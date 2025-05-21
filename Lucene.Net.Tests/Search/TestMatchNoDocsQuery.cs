using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Search;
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
public class TestMatchNoDocsQuery : LuceneTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
    }

    public virtual void TestSimple()
    {
        MatchNoDocsQuery query = new MatchNoDocsQuery();
        AssertEquals(query.ToString(), "MatchNoDocsQuery(\"\")");
        query = new MatchNoDocsQuery("field 'title' not found");
        AssertEquals(query.ToString(), "MatchNoDocsQuery(\"field 'title' not found\")");
        Query rewrite = query.Rewrite(null);
        AssertTrue(rewrite is MatchNoDocsQuery);
        AssertEquals(rewrite.ToString(), "MatchNoDocsQuery(\"field 'title' not found\")");
    }

    public virtual void TestQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
        AddDoc("one", iw);
        AddDoc("two", iw);
        AddDoc("three", iw);
        IndexReader ir = DirectoryReader.Open(iw);
        IndexSearcher searcher = new IndexSearcher(ir);
        Query query = new MatchNoDocsQuery("field not found");
        AssertEquals(searcher.Count(query), 0);
        ScoreDoc[] hits;
        hits = searcher.Search(new MatchNoDocsQuery(), 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        AssertEquals(query.ToString(), "MatchNoDocsQuery(\"field not found\")");
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new BooleanClause(new TermQuery(new Term("key", "five")), BooleanClause.Occur.SHOULD));
        bq.Add(new BooleanClause(new MatchNoDocsQuery("field not found"), BooleanClause.Occur.MUST));
        query = bq.Build();
        AssertEquals(searcher.Count(query), 0);
        hits = searcher.Search(new MatchNoDocsQuery(), 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        AssertEquals(query.ToString(), "key:five +MatchNoDocsQuery(\"field not found\")");
        bq = new BooleanQuery.Builder();
        bq.Add(new BooleanClause(new TermQuery(new Term("key", "one")), BooleanClause.Occur.SHOULD));
        bq.Add(new BooleanClause(new MatchNoDocsQuery("field not found"), BooleanClause.Occur.SHOULD));
        query = bq.Build();
        AssertEquals(query.ToString(), "key:one MatchNoDocsQuery(\"field not found\")");
        AssertEquals(searcher.Count(query), 1);
        hits = searcher.Search(query, 1000).scoreDocs;
        Query rewrite = query.Rewrite(searcher);
        AssertEquals(1, hits.Length);
        AssertEquals(rewrite.ToString(), "key:one");
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestEquals()
    {
        Query q1 = new MatchNoDocsQuery();
        Query q2 = new MatchNoDocsQuery();
        AssertTrue(q1.Equals(q2));
        QueryUtils.Check(q1);
    }

    private void AddDoc(string text, Org.Apache.Lucene.Index.IndexWriter iw)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = NewTextField("key", text, Field.Store.YES);
        doc.Add(f);
        iw.AddDocument(doc);
    }
}