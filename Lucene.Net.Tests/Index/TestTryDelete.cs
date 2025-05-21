using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Index;
public class TestTryDelete : LuceneTestCase
{
    private static Org.Apache.Lucene.Index.IndexWriter GetWriter(Org.Apache.Lucene.Store.Directory directory)
    {
        MergePolicy policy = new LogByteSizeMergePolicy();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMergePolicy(policy);
        conf.SetOpenMode(OpenMode.CREATE_OR_APPEND);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, conf);
        return writer;
    }

    private static Org.Apache.Lucene.Store.Directory CreateIndex()
    {
        Org.Apache.Lucene.Store.Directory directory = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = GetWriter(directory);
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("foo", String.ValueOf(i), Store.YES));
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
        return directory;
    }

    public virtual void TestTryDeleteDocument()
    {
        Org.Apache.Lucene.Store.Directory directory = CreateIndex();
        Org.Apache.Lucene.Index.IndexWriter writer = GetWriter(directory);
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
        Org.Apache.Lucene.Store.Directory directory = CreateIndex();
        Org.Apache.Lucene.Index.IndexWriter writer = GetWriter(directory);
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
        Org.Apache.Lucene.Store.Directory directory = CreateIndex();
        Org.Apache.Lucene.Index.IndexWriter writer = GetWriter(directory);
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