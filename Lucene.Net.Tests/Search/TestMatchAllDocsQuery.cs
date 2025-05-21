using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestMatchAllDocsQuery : LuceneTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
    }

    public virtual void TestQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
        AddDoc("one", iw);
        AddDoc("two", iw);
        AddDoc("three four", iw);
        IndexReader ir = DirectoryReader.Open(iw);
        IndexSearcher @is = NewSearcher(ir);
        ScoreDoc[] hits;
        hits = @is.Search(new MatchAllDocsQuery(), 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals("one", @is.StoredFields().Document(hits[0].doc)["key"]);
        AssertEquals("two", @is.StoredFields().Document(hits[1].doc)["key"]);
        AssertEquals("three four", @is.StoredFields().Document(hits[2].doc)["key"]);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new MatchAllDocsQuery(), BooleanClause.Occur.MUST);
        bq.Add(new MatchAllDocsQuery(), BooleanClause.Occur.MUST);
        hits = @is.Search(bq.Build(), 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        bq = new BooleanQuery.Builder();
        bq.Add(new MatchAllDocsQuery(), BooleanClause.Occur.MUST);
        bq.Add(new TermQuery(new Term("key", "three")), BooleanClause.Occur.MUST);
        hits = @is.Search(bq.Build(), 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        iw.DeleteDocuments(new Term("key", "one"));
        ir.Dispose();
        ir = DirectoryReader.Open(iw);
        @is = NewSearcher(ir);
        hits = @is.Search(new MatchAllDocsQuery(), 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestEquals()
    {
        Query q1 = new MatchAllDocsQuery();
        Query q2 = new MatchAllDocsQuery();
        AssertTrue(q1.Equals(q2));
    }

    private void AddDoc(string text, Org.Apache.Lucene.Index.IndexWriter iw)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = NewTextField("key", text, Field.Store.YES);
        doc.Add(f);
        iw.AddDocument(doc);
    }

    public virtual void TestEarlyTermination()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
        int numDocs = 500;
        for (int i = 0; i < numDocs; i++)
        {
            AddDoc("doc" + i, iw);
        }

        IndexReader ir = DirectoryReader.Open(iw);
        IndexSearcher singleThreadedSearcher = NewSearcher(ir, true, true, false);
        int totalHitsThreshold = 200;
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(10, totalHitsThreshold);
        TopDocs topDocs = singleThreadedSearcher.Search(new MatchAllDocsQuery(), collectorManager);
        AssertEquals(totalHitsThreshold + 1, topDocs.totalHits.Value());
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
        IndexSearcher @is = NewSearcher(ir);
        collectorManager = new TopScoreDocCollectorManager(10, numDocs);
        topDocs = @is.Search(new MatchAllDocsQuery(), collectorManager);
        AssertEquals(numDocs, topDocs.totalHits.Value());
        AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.Relation());
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }
}