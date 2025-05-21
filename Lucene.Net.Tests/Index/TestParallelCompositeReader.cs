using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Search.BooleanClause;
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
public class TestParallelCompositeReader : LuceneTestCase
{
    private IndexSearcher parallel, single;
    private Org.Apache.Lucene.Store.Directory dir, dir1, dir2;
    public virtual void TestQueries()
    {
        single = Single(Random(), false);
        parallel = Parallel(Random(), false);
        Queries();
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

    public virtual void TestQueriesCompositeComposite()
    {
        single = Single(Random(), true);
        parallel = Parallel(Random(), true);
        Queries();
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

    private void Queries()
    {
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
    }

    public virtual void TestRefCounts1()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        Org.Apache.Lucene.Index.DirectoryReader ir1, ir2;
        // close subreaders, ParallelReader will not change refCounts, but close on its own close
        ParallelCompositeReader pr = new ParallelCompositeReader(ir1 = DirectoryReader.Open(dir1), ir2 = DirectoryReader.Open(dir2));
        IndexReader psub1 = pr.GetSequentialSubReaders()[0];
        // check RefCounts
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        AssertEquals(1, psub1.GetRefCount());
        pr.Dispose();
        AssertEquals(0, ir1.GetRefCount());
        AssertEquals(0, ir2.GetRefCount());
        AssertEquals(0, psub1.GetRefCount());
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestRefCounts2()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        Org.Apache.Lucene.Index.DirectoryReader ir1 = DirectoryReader.Open(dir1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = DirectoryReader.Open(dir2);
        // don't close subreaders, so ParallelReader will increment refcounts
        ParallelCompositeReader pr = new ParallelCompositeReader(false, ir1, ir2);
        IndexReader psub1 = pr.GetSequentialSubReaders()[0];
        // check RefCounts
        AssertEquals(2, ir1.GetRefCount());
        AssertEquals(2, ir2.GetRefCount());
        AssertEquals("refCount must be 1, as the synthetic reader was created by ParallelCompositeReader", 1, psub1.GetRefCount());
        pr.Dispose();
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        AssertEquals("refcount must be 0 because parent was closed", 0, psub1.GetRefCount());
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.GetRefCount());
        AssertEquals(0, ir2.GetRefCount());
        AssertEquals("refcount should not change anymore", 0, psub1.GetRefCount());
        dir1.Dispose();
        dir2.Dispose();
    }

    private void TestReaderClosedListener1(bool closeSubReaders, int wrapMultiReaderType)
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        CompositeReader ir2, ir1 = DirectoryReader.Open(dir1);
        switch (wrapMultiReaderType)
        {
            case 0:
                ir2 = ir1;
                break;
            case 1:
                // default case, does close subreaders:
                ir2 = new MultiReader(ir1);
                break;
            case 2:
                ir2 = new MultiReader(new CompositeReader[] { ir1 }, false);
                break;
            default:
                throw new InvalidOperationException();
                break;
        }

        // with overlapping
        ParallelCompositeReader pr = new ParallelCompositeReader(closeSubReaders, new CompositeReader[] { ir2 }, new CompositeReader[] { ir2 });
        AssertEquals(3, pr.Leaves().Count);
        AssertEquals(ir1.GetReaderCacheHelper(), pr.GetReaderCacheHelper());
        int i = 0;
        foreach (LeafReaderContext cxt in pr.Leaves())
        {
            LeafReader originalLeaf = ir1.Leaves()[i++].Reader();
            AssertEquals(originalLeaf.GetCoreCacheHelper(), cxt.Reader().GetCoreCacheHelper());
            AssertEquals(originalLeaf.GetReaderCacheHelper(), cxt.Reader().GetReaderCacheHelper());
        }

        pr.Dispose();
        if (!closeSubReaders)
        {
            ir1.Dispose();
        }

        // We have to close the extra MultiReader, because it will not close its own subreaders:
        if (wrapMultiReaderType == 2)
        {
            ir2.Dispose();
        }

        dir1.Dispose();
    }

    public virtual void TestReaderClosedListener1()
    {
        TestReaderClosedListener1(false, 0);
        TestReaderClosedListener1(true, 0);
        TestReaderClosedListener1(false, 1);
        TestReaderClosedListener1(true, 1);
        TestReaderClosedListener1(false, 2);
    }

    public virtual void TestCloseInnerReader()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        AssertEquals(1, ir1.GetSequentialSubReaders()[0].GetRefCount());
        // with overlapping
        ParallelCompositeReader pr = new ParallelCompositeReader(true, new CompositeReader[] { ir1 }, new CompositeReader[] { ir1 });
        IndexReader psub = pr.GetSequentialSubReaders()[0];
        AssertEquals(1, psub.GetRefCount());
        ir1.Dispose();
        AssertEquals("refCount of synthetic subreader should be unchanged", 1, psub.GetRefCount());
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            psub.StoredFields().Document(0);
        }));
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            pr.StoredFields().Document(0);
        }));
        // noop:
        pr.Dispose();
        AssertEquals(0, psub.GetRefCount());
        dir1.Dispose();
    }

    public virtual void TestIncompatibleIndexes1()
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
        Org.Apache.Lucene.Index.DirectoryReader ir1 = DirectoryReader.Open(dir1), ir2 = DirectoryReader.Open(dir2);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelCompositeReader(ir1, ir2);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelCompositeReader(Random().NextBoolean(), ir1, ir2);
        }));
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.GetRefCount());
        AssertEquals(0, ir2.GetRefCount());
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestIncompatibleIndexes2()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetInvalidStructuredDir2(Random());
        Org.Apache.Lucene.Index.DirectoryReader ir1 = DirectoryReader.Open(dir1), ir2 = DirectoryReader.Open(dir2);
        CompositeReader[] readers = new CompositeReader[]
        {
            ir1,
            ir2
        };
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelCompositeReader(readers);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelCompositeReader(Random().NextBoolean(), readers, readers);
        }));
        AssertEquals(1, ir1.GetRefCount());
        AssertEquals(1, ir2.GetRefCount());
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.GetRefCount());
        AssertEquals(0, ir2.GetRefCount());
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestIgnoreStoredFields()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        Org.Apache.Lucene.Store.Directory dir2 = GetDir2(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        CompositeReader ir2 = DirectoryReader.Open(dir2);
        // with overlapping
        ParallelCompositeReader pr = new ParallelCompositeReader(false, new CompositeReader[] { ir1, ir2 }, new CompositeReader[] { ir1 });
        AssertEquals("v1", pr.StoredFields().Document(0)["f1"]);
        AssertEquals("v1", pr.StoredFields().Document(0)["f2"]);
        AssertNull(pr.StoredFields().Document(0)["f3"]);
        AssertNull(pr.StoredFields().Document(0)["f4"]);
        // check that fields are there
        AssertNotNull(MultiTerms.GetTerms(pr, "f1"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f2"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f3"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f4"));
        pr.Dispose();
        // no stored fields at all
        pr = new ParallelCompositeReader(false, new CompositeReader[] { ir2 }, new CompositeReader[0]);
        AssertNull(pr.StoredFields().Document(0)["f1"]);
        AssertNull(pr.StoredFields().Document(0)["f2"]);
        AssertNull(pr.StoredFields().Document(0)["f3"]);
        AssertNull(pr.StoredFields().Document(0)["f4"]);
        // check that fields are there
        AssertNull(MultiTerms.GetTerms(pr, "f1"));
        AssertNull(MultiTerms.GetTerms(pr, "f2"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f3"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f4"));
        pr.Dispose();
        // without overlapping
        pr = new ParallelCompositeReader(true, new CompositeReader[] { ir2 }, new CompositeReader[] { ir1 });
        AssertEquals("v1", pr.StoredFields().Document(0)["f1"]);
        AssertEquals("v1", pr.StoredFields().Document(0)["f2"]);
        AssertNull(pr.StoredFields().Document(0)["f3"]);
        AssertNull(pr.StoredFields().Document(0)["f4"]);
        // check that fields are there
        AssertNull(MultiTerms.GetTerms(pr, "f1"));
        AssertNull(MultiTerms.GetTerms(pr, "f2"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f3"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f4"));
        pr.Dispose();
        // no main readers
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new ParallelCompositeReader(true, new CompositeReader[0], new CompositeReader[] { ir1 });
        }));
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestToString()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        ParallelCompositeReader pr = new ParallelCompositeReader(new CompositeReader[] { ir1 });
        string s = pr.ToString();
        AssertTrue("toString incorrect: " + s, s.StartsWith("ParallelCompositeReader(ParallelLeafReader("));
        pr.Dispose();
        dir1.Dispose();
    }

    public virtual void TestToStringCompositeComposite()
    {
        Org.Apache.Lucene.Store.Directory dir1 = GetDir1(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        ParallelCompositeReader pr = new ParallelCompositeReader(new CompositeReader[] { new MultiReader(ir1) });
        string s = pr.ToString();
        AssertTrue("toString incorrect (should be flattened): " + s, s.StartsWith("ParallelCompositeReader(ParallelLeafReader("));
        pr.Dispose();
        dir1.Dispose();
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
    private IndexSearcher Single(Random random, bool compositeComposite)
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
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("f1", "v3", Field.Store.YES));
        d3.Add(NewTextField("f2", "v3", Field.Store.YES));
        d3.Add(NewTextField("f3", "v3", Field.Store.YES));
        d3.Add(NewTextField("f4", "v3", Field.Store.YES));
        w.AddDocument(d3);
        Org.Apache.Lucene.Document.Document d4 = new Org.Apache.Lucene.Document.Document();
        d4.Add(NewTextField("f1", "v4", Field.Store.YES));
        d4.Add(NewTextField("f2", "v4", Field.Store.YES));
        d4.Add(NewTextField("f3", "v4", Field.Store.YES));
        d4.Add(NewTextField("f4", "v4", Field.Store.YES));
        w.AddDocument(d4);
        w.Dispose();
        CompositeReader ir;
        if (compositeComposite)
        {
            ir = new MultiReader(DirectoryReader.Open(dir), DirectoryReader.Open(dir));
        }
        else
        {
            ir = DirectoryReader.Open(dir);
        }

        return NewSearcher(ir);
    }

    // Fields 1 & 2 in one index, 3 & 4 in other, with ParallelReader:
    private IndexSearcher Parallel(Random random, bool compositeComposite)
    {
        dir1 = GetDir1(random);
        dir2 = GetDir2(random);
        CompositeReader rd1, rd2;
        if (compositeComposite)
        {
            rd1 = new MultiReader(DirectoryReader.Open(dir1), DirectoryReader.Open(dir1));
            rd2 = new MultiReader(DirectoryReader.Open(dir2), DirectoryReader.Open(dir2));
            AssertEquals(2, rd1.GetContext().Children().Count);
            AssertEquals(2, rd2.GetContext().Children().Count);
        }
        else
        {
            rd1 = DirectoryReader.Open(dir1);
            rd2 = DirectoryReader.Open(dir2);
            AssertEquals(3, rd1.GetContext().Children().Count);
            AssertEquals(3, rd2.GetContext().Children().Count);
        }

        ParallelCompositeReader pr = new ParallelCompositeReader(rd1, rd2);
        return NewSearcher(pr);
    }

    // subreader structure: (1,2,1)
    private Org.Apache.Lucene.Store.Directory GetDir1(Random random)
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(random)).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("f1", "v1", Field.Store.YES));
        d1.Add(NewTextField("f2", "v1", Field.Store.YES));
        w1.AddDocument(d1);
        w1.Commit();
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("f1", "v2", Field.Store.YES));
        d2.Add(NewTextField("f2", "v2", Field.Store.YES));
        w1.AddDocument(d2);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("f1", "v3", Field.Store.YES));
        d3.Add(NewTextField("f2", "v3", Field.Store.YES));
        w1.AddDocument(d3);
        w1.Commit();
        Org.Apache.Lucene.Document.Document d4 = new Org.Apache.Lucene.Document.Document();
        d4.Add(NewTextField("f1", "v4", Field.Store.YES));
        d4.Add(NewTextField("f2", "v4", Field.Store.YES));
        w1.AddDocument(d4);
        w1.Dispose();
        return dir1;
    }

    // subreader structure: (1,2,1)
    private Org.Apache.Lucene.Store.Directory GetDir2(Random random)
    {
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(random)).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("f3", "v1", Field.Store.YES));
        d1.Add(NewTextField("f4", "v1", Field.Store.YES));
        w2.AddDocument(d1);
        w2.Commit();
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("f3", "v2", Field.Store.YES));
        d2.Add(NewTextField("f4", "v2", Field.Store.YES));
        w2.AddDocument(d2);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("f3", "v3", Field.Store.YES));
        d3.Add(NewTextField("f4", "v3", Field.Store.YES));
        w2.AddDocument(d3);
        w2.Commit();
        Org.Apache.Lucene.Document.Document d4 = new Org.Apache.Lucene.Document.Document();
        d4.Add(NewTextField("f3", "v4", Field.Store.YES));
        d4.Add(NewTextField("f4", "v4", Field.Store.YES));
        w2.AddDocument(d4);
        w2.Dispose();
        return dir2;
    }

    // this dir has a different subreader structure (1,1,2);
    private Org.Apache.Lucene.Store.Directory GetInvalidStructuredDir2(Random random)
    {
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(random)).SetMergePolicy(NoMergePolicy.INSTANCE));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("f3", "v1", Field.Store.YES));
        d1.Add(NewTextField("f4", "v1", Field.Store.YES));
        w2.AddDocument(d1);
        w2.Commit();
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("f3", "v2", Field.Store.YES));
        d2.Add(NewTextField("f4", "v2", Field.Store.YES));
        w2.AddDocument(d2);
        w2.Commit();
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("f3", "v3", Field.Store.YES));
        d3.Add(NewTextField("f4", "v3", Field.Store.YES));
        w2.AddDocument(d3);
        Org.Apache.Lucene.Document.Document d4 = new Org.Apache.Lucene.Document.Document();
        d4.Add(NewTextField("f3", "v4", Field.Store.YES));
        d4.Add(NewTextField("f4", "v4", Field.Store.YES));
        w2.AddDocument(d4);
        w2.Dispose();
        return dir2;
    }
}