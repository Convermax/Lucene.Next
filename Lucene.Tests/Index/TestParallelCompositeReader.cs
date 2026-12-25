using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestParallelCompositeReader : LuceneTestCase
{
    private IndexSearcher parallel, single;
    private Directory dir, dir1, dir2;
    public virtual void TestQueries()
    {
        single = Single(Random(), false);
        parallel = Parallel(Random(), false);
        Queries();
        single.IndexReader.Dispose();
        single = null;
        parallel.IndexReader.Dispose();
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
        single.IndexReader.Dispose();
        single = null;
        parallel.IndexReader.Dispose();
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
        bq1.Add(new TermQuery(new Term("f1", "v1")), Occur.Must);
        bq1.Add(new TermQuery(new Term("f4", "v1")), Occur.Must);
        QueryTest(bq1.Build());
    }

    public virtual void TestRefCounts1()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        DirectoryReader ir1, ir2;
        // close subreaders, ParallelReader will not change refCounts, but close on its own close
        ParallelCompositeReader pr = new ParallelCompositeReader(ir1 = DirectoryReader.Open(dir1), ir2 = DirectoryReader.Open(dir2));
        IndexReader psub1 = pr.SequentialSubReaders[0];
        // check RefCounts
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        AssertEquals(1, psub1.RefCount);
        pr.Dispose();
        AssertEquals(0, ir1.RefCount);
        AssertEquals(0, ir2.RefCount);
        AssertEquals(0, psub1.RefCount);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestRefCounts2()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        DirectoryReader ir1 = DirectoryReader.Open(dir1);
        DirectoryReader ir2 = DirectoryReader.Open(dir2);
        // don't close subreaders, so ParallelReader will increment refcounts
        ParallelCompositeReader pr = new ParallelCompositeReader(false, ir1, ir2);
        IndexReader psub1 = pr.SequentialSubReaders[0];
        // check RefCounts
        AssertEquals(2, ir1.RefCount);
        AssertEquals(2, ir2.RefCount);
        AssertEquals("refCount must be 1, as the synthetic reader was created by ParallelCompositeReader", 1, psub1.RefCount);
        pr.Dispose();
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        AssertEquals("refcount must be 0 because parent was closed", 0, psub1.RefCount);
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.RefCount);
        AssertEquals(0, ir2.RefCount);
        AssertEquals("refcount should not change anymore", 0, psub1.RefCount);
        dir1.Dispose();
        dir2.Dispose();
    }

    private void TestReaderClosedListener1(bool closeSubReaders, int wrapMultiReaderType)
    {
        Directory dir1 = GetDir1(Random());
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
        }

        // with overlapping
        ParallelCompositeReader pr = new ParallelCompositeReader(closeSubReaders, new CompositeReader[] { ir2 }, new CompositeReader[] { ir2 });
        AssertEquals(3, pr.Leaves.Count);
        AssertEquals(ir1.ReaderCacheHelper, pr.ReaderCacheHelper);
        int i = 0;
        foreach (LeafReaderContext cxt in pr.Leaves)
        {
            LeafReader originalLeaf = ir1.Leaves[i++].Reader;
            AssertEquals(originalLeaf.CoreCacheHelper, cxt.Reader.CoreCacheHelper);
            AssertEquals(originalLeaf.ReaderCacheHelper, cxt.Reader.ReaderCacheHelper);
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
        Directory dir1 = GetDir1(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        AssertEquals(1, ir1.SequentialSubReaders[0].RefCount);
        // with overlapping
        ParallelCompositeReader pr = new ParallelCompositeReader(true, new CompositeReader[] { ir1 }, new CompositeReader[] { ir1 });
        IndexReader psub = pr.SequentialSubReaders[0];
        AssertEquals(1, psub.RefCount);
        ir1.Dispose();
        AssertEquals("refCount of synthetic subreader should be unchanged", 1, psub.RefCount);
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            psub.GetStoredFields().GetDocument(0);
        });
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            pr.GetStoredFields().GetDocument(0);
        });
        // noop:
        pr.Dispose();
        AssertEquals(0, psub.RefCount);
        dir1.Dispose();
    }

    public virtual void TestIncompatibleIndexes1()
    {
        // two documents:
        Directory dir1 = GetDir1(Random());
        // one document only:
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d3 = new Document();
        d3.Add(NewTextField("f3", "v1", Field.Store.Yes));
        w2.AddDocument(d3);
        w2.Dispose();
        DirectoryReader ir1 = DirectoryReader.Open(dir1), ir2 = DirectoryReader.Open(dir2);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelCompositeReader(ir1, ir2);
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelCompositeReader(Random().NextBoolean(), ir1, ir2);
        });
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.RefCount);
        AssertEquals(0, ir2.RefCount);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestIncompatibleIndexes2()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetInvalidStructuredDir2(Random());
        DirectoryReader ir1 = DirectoryReader.Open(dir1), ir2 = DirectoryReader.Open(dir2);
        CompositeReader[] readers = new CompositeReader[]
        {
            ir1,
            ir2
        };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelCompositeReader(readers);
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelCompositeReader(Random().NextBoolean(), readers, readers);
        });
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.RefCount);
        AssertEquals(0, ir2.RefCount);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestIgnoreStoredFields()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        CompositeReader ir2 = DirectoryReader.Open(dir2);
        // with overlapping
        ParallelCompositeReader pr = new ParallelCompositeReader(false, new CompositeReader[] { ir1, ir2 }, new CompositeReader[] { ir1 });
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f1"]);
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f2"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f3"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f4"]);
        // check that fields are there
        AssertNotNull(MultiTerms.GetTerms(pr, "f1"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f2"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f3"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f4"));
        pr.Dispose();
        // no stored fields at all
        pr = new ParallelCompositeReader(false, new CompositeReader[] { ir2 }, new CompositeReader[0]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f1"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f2"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f3"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f4"]);
        // check that fields are there
        AssertNull(MultiTerms.GetTerms(pr, "f1"));
        AssertNull(MultiTerms.GetTerms(pr, "f2"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f3"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f4"));
        pr.Dispose();
        // without overlapping
        pr = new ParallelCompositeReader(true, new CompositeReader[] { ir2 }, new CompositeReader[] { ir1 });
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f1"]);
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f2"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f3"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f4"]);
        // check that fields are there
        AssertNull(MultiTerms.GetTerms(pr, "f1"));
        AssertNull(MultiTerms.GetTerms(pr, "f2"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f3"));
        AssertNotNull(MultiTerms.GetTerms(pr, "f4"));
        pr.Dispose();
        // no main readers
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelCompositeReader(true, new CompositeReader[0], new CompositeReader[] { ir1 });
        });
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestToString()
    {
        Directory dir1 = GetDir1(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        ParallelCompositeReader pr = new ParallelCompositeReader(new CompositeReader[] { ir1 });
        string s = pr.ToString();
        AssertTrue("toString incorrect: " + s, s.StartsWith("ParallelCompositeReader(ParallelLeafReader("));
        pr.Dispose();
        dir1.Dispose();
    }

    public virtual void TestToStringCompositeComposite()
    {
        Directory dir1 = GetDir1(Random());
        CompositeReader ir1 = DirectoryReader.Open(dir1);
        ParallelCompositeReader pr = new ParallelCompositeReader(new CompositeReader[] { new MultiReader(ir1) });
        string s = pr.ToString();
        AssertTrue("toString incorrect (should be flattened): " + s, s.StartsWith("ParallelCompositeReader(ParallelLeafReader("));
        pr.Dispose();
        dir1.Dispose();
    }

    private void QueryTest(Query query)
    {
        ScoreDoc[] parallelHits = parallel.Search(query, 1000).ScoreDocs;
        ScoreDoc[] singleHits = single.Search(query, 1000).ScoreDocs;
        AssertEquals(parallelHits.Length, singleHits.Length);
        StoredFields parallelFields = parallel.GetStoredFields();
        StoredFields singleFields = single.GetStoredFields();
        for (int i = 0; i < parallelHits.Length; i++)
        {
            AssertEquals(parallelHits[i].Score, singleHits[i].Score, 0.001F);
            Document docParallel = parallelFields.GetDocument(parallelHits[i].Doc);
            Document docSingle = singleFields.GetDocument(singleHits[i].Doc);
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
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(random)));
        Document d1 = new Document();
        d1.Add(NewTextField("f1", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f2", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f3", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f4", "v1", Field.Store.Yes));
        w.AddDocument(d1);
        Document d2 = new Document();
        d2.Add(NewTextField("f1", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f2", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f3", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f4", "v2", Field.Store.Yes));
        w.AddDocument(d2);
        Document d3 = new Document();
        d3.Add(NewTextField("f1", "v3", Field.Store.Yes));
        d3.Add(NewTextField("f2", "v3", Field.Store.Yes));
        d3.Add(NewTextField("f3", "v3", Field.Store.Yes));
        d3.Add(NewTextField("f4", "v3", Field.Store.Yes));
        w.AddDocument(d3);
        Document d4 = new Document();
        d4.Add(NewTextField("f1", "v4", Field.Store.Yes));
        d4.Add(NewTextField("f2", "v4", Field.Store.Yes));
        d4.Add(NewTextField("f3", "v4", Field.Store.Yes));
        d4.Add(NewTextField("f4", "v4", Field.Store.Yes));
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
            AssertEquals(2, rd1.Context.Children.Count);
            AssertEquals(2, rd2.Context.Children.Count);
        }
        else
        {
            rd1 = DirectoryReader.Open(dir1);
            rd2 = DirectoryReader.Open(dir2);
            AssertEquals(3, rd1.Context.Children.Count);
            AssertEquals(3, rd2.Context.Children.Count);
        }

        ParallelCompositeReader pr = new ParallelCompositeReader(rd1, rd2);
        return NewSearcher(pr);
    }

    // subreader structure: (1,2,1)
    private Directory GetDir1(Random random)
    {
        Directory dir1 = NewDirectory();
        IndexWriter w1 = new IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(random), NoMergePolicy.Instance));
        Document d1 = new Document();
        d1.Add(NewTextField("f1", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f2", "v1", Field.Store.Yes));
        w1.AddDocument(d1);
        w1.Commit();
        Document d2 = new Document();
        d2.Add(NewTextField("f1", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f2", "v2", Field.Store.Yes));
        w1.AddDocument(d2);
        Document d3 = new Document();
        d3.Add(NewTextField("f1", "v3", Field.Store.Yes));
        d3.Add(NewTextField("f2", "v3", Field.Store.Yes));
        w1.AddDocument(d3);
        w1.Commit();
        Document d4 = new Document();
        d4.Add(NewTextField("f1", "v4", Field.Store.Yes));
        d4.Add(NewTextField("f2", "v4", Field.Store.Yes));
        w1.AddDocument(d4);
        w1.Dispose();
        return dir1;
    }

    // subreader structure: (1,2,1)
    private Directory GetDir2(Random random)
    {
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(random), NoMergePolicy.Instance));
        Document d1 = new Document();
        d1.Add(NewTextField("f3", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f4", "v1", Field.Store.Yes));
        w2.AddDocument(d1);
        w2.Commit();
        Document d2 = new Document();
        d2.Add(NewTextField("f3", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f4", "v2", Field.Store.Yes));
        w2.AddDocument(d2);
        Document d3 = new Document();
        d3.Add(NewTextField("f3", "v3", Field.Store.Yes));
        d3.Add(NewTextField("f4", "v3", Field.Store.Yes));
        w2.AddDocument(d3);
        w2.Commit();
        Document d4 = new Document();
        d4.Add(NewTextField("f3", "v4", Field.Store.Yes));
        d4.Add(NewTextField("f4", "v4", Field.Store.Yes));
        w2.AddDocument(d4);
        w2.Dispose();
        return dir2;
    }

    // this dir has a different subreader structure (1,1,2);
    private Directory GetInvalidStructuredDir2(Random random)
    {
        Directory dir2 = NewDirectory();
        IndexWriter w2 = new IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(random), NoMergePolicy.Instance));
        Document d1 = new Document();
        d1.Add(NewTextField("f3", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f4", "v1", Field.Store.Yes));
        w2.AddDocument(d1);
        w2.Commit();
        Document d2 = new Document();
        d2.Add(NewTextField("f3", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f4", "v2", Field.Store.Yes));
        w2.AddDocument(d2);
        w2.Commit();
        Document d3 = new Document();
        d3.Add(NewTextField("f3", "v3", Field.Store.Yes));
        d3.Add(NewTextField("f4", "v3", Field.Store.Yes));
        w2.AddDocument(d3);
        Document d4 = new Document();
        d4.Add(NewTextField("f3", "v4", Field.Store.Yes));
        d4.Add(NewTextField("f4", "v4", Field.Store.Yes));
        w2.AddDocument(d4);
        w2.Dispose();
        return dir2;
    }
}
