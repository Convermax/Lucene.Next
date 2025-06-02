using Lucene.Document;
using static Lucene.Document.Field;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Index;
public class TestTryDelete : LuceneTestCase
{
    private static Lucene.Index.IndexWriter GetWriter(Lucene.Store.Directory directory)
    {
        MergePolicy policy = new LogByteSizeMergePolicy();
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergePolicy(policy);
        conf.SetOpenMode(OpenMode.CREATE_OR_APPEND);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, conf);
        return writer;
    }

    private static Lucene.Store.Directory CreateIndex()
    {
        Lucene.Store.Directory directory = new ByteBuffersDirectory();
        Lucene.Index.IndexWriter writer = GetWriter(directory);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("foo", String.ValueOf(i), Store.YES));
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
        return directory;
    }

    public virtual void TestTryDeleteDocument()
    {
        Lucene.Store.Directory directory = CreateIndex();
        Lucene.Index.IndexWriter writer = GetWriter(directory);
        ReferenceManager<IndexSearcher> mgr = new SearcherManager(writer, new SearcherFactory());
        IndexSearcher searcher = mgr.Acquire();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(1, topDocs.totalHits.Value());
        long result;
        if (Random().NextBoolean())
        {
            IndexReader r = DirectoryReader.Open(writer);
            result = writer.TryDeleteDocument(r, 0);
            r.Dispose();
        }
        else
        {
            result = writer.TryDeleteDocument(searcher.GetIndexReader(), 0);
        }

        // The tryDeleteDocument should have succeeded:
        AssertTrue(result != -1);
        AssertTrue(writer.HasDeletions());
        if (Random().NextBoolean())
        {
            writer.Commit();
        }

        AssertTrue(writer.HasDeletions());
        mgr.MaybeRefresh();
        searcher = mgr.Acquire();
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.Value());
    }

    public virtual void TestTryDeleteDocumentCloseAndReopen()
    {
        Lucene.Store.Directory directory = CreateIndex();
        Lucene.Index.IndexWriter writer = GetWriter(directory);
        ReferenceManager<IndexSearcher> mgr = new SearcherManager(writer, new SearcherFactory());
        IndexSearcher searcher = mgr.Acquire();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(1, topDocs.totalHits.Value());
        long result = writer.TryDeleteDocument(DirectoryReader.Open(writer), 0);
        AssertTrue(result != -1);
        writer.Commit();
        AssertTrue(writer.HasDeletions());
        mgr.MaybeRefresh();
        searcher = mgr.Acquire();
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.Value());
        writer.Dispose();
        searcher = new IndexSearcher(DirectoryReader.Open(directory));
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.Value());
    }

    public virtual void TestDeleteDocuments()
    {
        Lucene.Store.Directory directory = CreateIndex();
        Lucene.Index.IndexWriter writer = GetWriter(directory);
        ReferenceManager<IndexSearcher> mgr = new SearcherManager(writer, new SearcherFactory());
        IndexSearcher searcher = mgr.Acquire();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(1, topDocs.totalHits.Value());
        long result = writer.DeleteDocuments(new TermQuery(new Term("foo", "0")));
        AssertTrue(result != -1);
        AssertTrue(writer.HasDeletions());
        mgr.MaybeRefresh();
        searcher = mgr.Acquire();
        topDocs = searcher.Search(new TermQuery(new Term("foo", "0")), 100);
        AssertEquals(0, topDocs.totalHits.Value());
    }
}