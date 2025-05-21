using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestParallelLeafReader : LuceneTestCase
{
    private IndexSearcher parallel, single;
    private Org.Apache.Lucene.Store.Directory dir, dir1, dir2;
    public virtual void TestQueries()
    {
        single = Single(Random());
        parallel = Parallel(Random());
        QueryTest(new TermQuery(new Term("f1", "v1")));
        QueryTest(new TermQuery(new Term("f1", "v2")));
        QueryTest(new TermQuery(new Term("f2", "v1")));
        QueryTest(new TermQuery(new Term("f2", "v2")));
        QueryTest(new TermQuery(new Term("f3", "v1")));
        QueryTest(new TermQuery(new Term("f3", "v2")));
        QueryTest(new TermQuery(new Term("f4", "v1")));
        QueryTest(new TermQuery(new Term("f4", "v2")));
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(new TermQuery(new Term("f1", "v1")), Occur.MUST);
        bq1.Add(new TermQuery(new Term("f4", "v1")), Occur.MUST);
        QueryTest(bq1.Build());
        single.GetIndexReader().Dispose();
        single = null;
        parallel.GetIndexReader().Dispose();
        parallel = null;
        dir.Dispose();
        dir = null;
        dir1.Dispose();
        dir1 = null;
        dir2.Dispose();
        dir2 = null;
    }

    public virtual void TestFieldNames()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        ParallelLeafReader pr = new ParallelLeafReader(GetOnlyLeafReader(DirectoryReader.Open(dir1)), GetOnlyLeafReader(DirectoryReader.Open(dir2)));
        FieldInfos fieldInfos = pr.GetFieldInfos();
        AssertEquals(4, fieldInfos.Count);
        AssertNotNull(fieldInfos.FieldInfo("f1"));
        AssertNotNull(fieldInfos.FieldInfo("f2"));
        AssertNotNull(fieldInfos.FieldInfo("f3"));
        AssertNotNull(fieldInfos.FieldInfo("f4"));
        pr.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestRefCounts1()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        LeafReader ir1, ir2;
        // close subreaders, ParallelReader will not change refCounts, but close on its own close
        ParallelLeafReader pr = new ParallelLeafReader(ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1)), ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2)));
        // check RefCounts
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        pr.Dispose();
        AssertEquals(0, ir1.GetRefCount());
        AssertEquals(0, ir2.GetRefCount());
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestRefCounts2()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        LeafReader ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2));
        // don't close subreaders, so ParallelReader will increment refcounts
        ParallelLeafReader pr = new ParallelLeafReader(false, ir1, ir2);
        // check RefCounts
        AssertEquals(2, ir1.GetRefCount());
        AssertEquals(2, ir2.GetRefCount());
        pr.Dispose();
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.GetRefCount());
        AssertEquals(0, ir2.GetRefCount());
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestCloseInnerReader()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        // with overlapping
        ParallelLeafReader pr = new ParallelLeafReader(true, new LeafReader[] { ir1 }, new LeafReader[] { ir1 });
        ir1.Dispose();
        // should already be closed because inner reader is closed!
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            pr.StoredFields().Document(0);
        }));
        // noop:
        pr.Dispose();
        dir1.Dispose();
    }

    public virtual void TestIncompatibleIndexes()
    {
        // two documents:
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        // one document only:
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("f3", "v1", Field.Store.YES));
        w2.AddDocument(d3);
        w2.Dispose();
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        LeafReader ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2));
        // indexes don't have the same number of documents
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelLeafReader(ir1, ir2);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelLeafReader(Random().NextBoolean(), new LeafReader[] { ir1, ir2 }, new LeafReader[] { ir1, ir2 });
        }));
        // check RefCounts
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        ir1.Dispose();
        ir2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestIgnoreStoredFields()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        LeafReader ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2));
        // with overlapping
        ParallelLeafReader pr = new ParallelLeafReader(false, new LeafReader[] { ir1, ir2 }, new LeafReader[] { ir1 });
        AssertEquals("v1", pr.StoredFields().Document(0)["f1"]);
        AssertEquals("v1", pr.StoredFields().Document(0)["f2"]);
        AssertNull(pr.StoredFields().Document(0)["f3"]);
        AssertNull(pr.StoredFields().Document(0)["f4"]);
        // check that fields are there
        AssertNotNull(pr.Terms("f1"));
        AssertNotNull(pr.Terms("f2"));
        AssertNotNull(pr.Terms("f3"));
        AssertNotNull(pr.Terms("f4"));
        pr.Dispose();
        // no stored fields at all
        pr = new ParallelLeafReader(false, new LeafReader[] { ir2 }, new LeafReader[0]);
        AssertNull(pr.StoredFields().Document(0)["f1"]);
        AssertNull(pr.StoredFields().Document(0)["f2"]);
        AssertNull(pr.StoredFields().Document(0)["f3"]);
        AssertNull(pr.StoredFields().Document(0)["f4"]);
        // check that fields are there
        AssertNull(pr.Terms("f1"));
        AssertNull(pr.Terms("f2"));
        AssertNotNull(pr.Terms("f3"));
        AssertNotNull(pr.Terms("f4"));
        pr.Dispose();
        // without overlapping
        pr = new ParallelLeafReader(true, new LeafReader[] { ir2 }, new LeafReader[] { ir1 });
        AssertEquals("v1", pr.StoredFields().Document(0)["f1"]);
        AssertEquals("v1", pr.StoredFields().Document(0)["f2"]);
        AssertNull(pr.StoredFields().Document(0)["f3"]);
        AssertNull(pr.StoredFields().Document(0)["f4"]);
        // check that fields are there
        AssertNull(pr.Terms("f1"));
        AssertNull(pr.Terms("f2"));
        AssertNotNull(pr.Terms("f3"));
        AssertNotNull(pr.Terms("f4"));
        pr.Dispose();
        // no main readers
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelLeafReader(true, new LeafReader[0], new LeafReader[] { ir1 });
        }));
        dir1.Dispose();
        dir2.Dispose();
    }

    private void QueryTest(Query query)
    {
        ScoreDoc[] parallelHits = parallel.Search(query, 1000).scoreDocs;
        ScoreDoc[] singleHits = single.Search(query, 1000).scoreDocs;
        AssertEquals(parallelHits.Length, singleHits.Length);
        StoredFields parallelFields = parallel.StoredFields();
        StoredFields singleFields = single.StoredFields();
        for (int i = 0; i < parallelHits.Length; i++)
        {
            AssertEquals(parallelHits[i].score, singleHits[i].score, 0.001F);
            Org.Apache.Lucene.Document.Document docParallel = parallelFields.Document(parallelHits[i].doc);
            Org.Apache.Lucene.Document.Document docSingle = singleFields.Document(singleHits[i].doc);
            AssertEquals(docParallel["f1"], docSingle["f1"]);
            AssertEquals(docParallel["f2"], docSingle["f2"]);
            AssertEquals(docParallel["f3"], docSingle["f3"]);
            AssertEquals(docParallel["f4"], docSingle["f4"]);
        }
    }

    // Fields 1-4 indexed together:
    private IndexSearcher Single(Random random)
    {
        dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("f1", "v1", Field.Store.YES));
        d1.Add(NewTextField("f2", "v1", Field.Store.YES));
        d1.Add(NewTextField("f3", "v1", Field.Store.YES));
        d1.Add(NewTextField("f4", "v1", Field.Store.YES));
        w.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("f1", "v2", Field.Store.YES));
        d2.Add(NewTextField("f2", "v2", Field.Store.YES));
        d2.Add(NewTextField("f3", "v2", Field.Store.YES));
        d2.Add(NewTextField("f4", "v2", Field.Store.YES));
        w.AddDocument(d2);
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader ir = DirectoryReader.Open(dir);
        return NewSearcher(ir);
    }

    // Fields 1 & 2 in one index, 3 & 4 in other, with ParallelReader:
    private IndexSearcher Parallel(Random random)
    {
        dir1 = GetDir1(random);
        dir2 = GetDir2(random);
        ParallelLeafReader pr = new ParallelLeafReader(GetOnlyLeafReader(DirectoryReader.Open(dir1)), GetOnlyLeafReader(DirectoryReader.Open(dir2)));
        TestUtil.CheckReader(pr);
        return NewSearcher(pr);
    }

    private Org.Apache.Lucene.Store.Directory GetDir1(Random random)
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new LogDocMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, conf);
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("f1", "v1", Field.Store.YES));
        d1.Add(NewTextField("f2", "v1", Field.Store.YES));
        w1.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("f1", "v2", Field.Store.YES));
        d2.Add(NewTextField("f2", "v2", Field.Store.YES));
        w1.AddDocument(d2);
        w1.ForceMerge(1);
        w1.Dispose();
        return dir1;
    }

    private Org.Apache.Lucene.Store.Directory GetDir2(Random random)
    {
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new LogDocMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, conf);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("f3", "v1", Field.Store.YES));
        d3.Add(NewTextField("f4", "v1", Field.Store.YES));
        w2.AddDocument(d3);
        Org.Apache.Lucene.Document.Document d4 = new Org.Apache.Lucene.Document.Document();
        d4.Add(NewTextField("f3", "v2", Field.Store.YES));
        d4.Add(NewTextField("f4", "v2", Field.Store.YES));
        w2.AddDocument(d4);
        w2.ForceMerge(1);
        w2.Dispose();
        return dir2;
    }

    // not ok to have one leaf w/ index sort and another with a different index sort
    public virtual void TestWithIndexSort1()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SetIndexSort(new Sort(new SortField("foo", SortField.Type.INT)));
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc1);
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.ForceMerge(1);
        w1.Dispose();
        IndexReader r1 = DirectoryReader.Open(dir1);
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetIndexSort(new Sort(new SortField("bar", SortField.Type.INT)));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc2);
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
        w2.Commit();
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
        w2.ForceMerge(1);
        w2.Dispose();
        IndexReader r2 = DirectoryReader.Open(dir2);
        string message = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelLeafReader(GetOnlyLeafReader(r1), GetOnlyLeafReader(r2));
        })).GetMessage();
        AssertEquals("cannot combine LeafReaders that have different index sorts: saw both sort=<int: \"foo\"> and <int: \"bar\">", message);
        IOUtils.Dispose(r1, dir1, r2, dir2);
    }

    // ok to have one leaf w/ index sort and the other with no sort
    public virtual void TestWithIndexSort2()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.SetIndexSort(new Sort(new SortField("foo", SortField.Type.INT)));
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc1);
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.Commit();
        w1.AddDocument(new Org.Apache.Lucene.Document.Document());
        w1.ForceMerge(1);
        w1.Dispose();
        IndexReader r1 = DirectoryReader.Open(dir1);
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, iwc2);
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
        w2.AddDocument(new Org.Apache.Lucene.Document.Document());
        w2.Dispose();
        IndexReader r2 = DirectoryReader.Open(dir2);
        new ParallelLeafReader(false, GetOnlyLeafReader(r1), GetOnlyLeafReader(r2)).Dispose();
        new ParallelLeafReader(false, GetOnlyLeafReader(r2), GetOnlyLeafReader(r1)).Dispose();
        IOUtils.Dispose(r1, dir1, r2, dir2);
    }

    public virtual void TestWithDocValuesUpdates()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, iwc1);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(NewTextField("name", "billy", Field.Store.NO));
        d.Add(new NumericDocValuesField("age", 21));
        w1.AddDocument(d);
        w1.Commit();
        w1.UpdateNumericDocValue(new Term("name", "billy"), "age", 22);
        w1.Dispose();
        IndexReader r1 = DirectoryReader.Open(dir1);
        LeafReader lr = new ParallelLeafReader(false, GetOnlyLeafReader(r1));
        NumericDocValues dv = lr.GetNumericDocValues("age");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(22, dv.LongValue());
        AssertEquals(1, lr.GetFieldInfos().FieldInfo("age").GetDocValuesGen());
        IOUtils.Dispose(lr, r1, dir1);
    }
}