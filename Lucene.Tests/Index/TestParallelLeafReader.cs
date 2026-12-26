using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestParallelLeafReader : LuceneTestCase
{
    private IndexSearcher parallel, single;
    private Directory dir, dir1, dir2;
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
        bq1.Add(new TermQuery(new Term("f1", "v1")), Occur.Must);
        bq1.Add(new TermQuery(new Term("f4", "v1")), Occur.Must);
        QueryTest(bq1.Build());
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

    public virtual void TestFieldNames()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        ParallelLeafReader pr = new ParallelLeafReader(GetOnlyLeafReader(DirectoryReader.Open(dir1)), GetOnlyLeafReader(DirectoryReader.Open(dir2)));
        FieldInfos fieldInfos = pr.FieldInfos;
        AssertEquals(4, fieldInfos.Count());
        AssertNotNull(fieldInfos.GetFieldInfo("f1"));
        AssertNotNull(fieldInfos.GetFieldInfo("f2"));
        AssertNotNull(fieldInfos.GetFieldInfo("f3"));
        AssertNotNull(fieldInfos.GetFieldInfo("f4"));
        pr.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestRefCounts1()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        LeafReader ir1, ir2;
        // close subreaders, ParallelReader will not change refCounts, but close on its own close
        ParallelLeafReader pr = new ParallelLeafReader(ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1)), ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2)));
        // check RefCounts
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        pr.Dispose();
        AssertEquals(0, ir1.RefCount);
        AssertEquals(0, ir2.RefCount);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestRefCounts2()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        LeafReader ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2));
        // don't close subreaders, so ParallelReader will increment refcounts
        ParallelLeafReader pr = new ParallelLeafReader(false, ir1, ir2);
        // check RefCounts
        AssertEquals(2, ir1.RefCount);
        AssertEquals(2, ir2.RefCount);
        pr.Dispose();
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        ir1.Dispose();
        ir2.Dispose();
        AssertEquals(0, ir1.RefCount);
        AssertEquals(0, ir2.RefCount);
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestCloseInnerReader()
    {
        Directory dir1 = GetDir1(Random());
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        // with overlapping
        ParallelLeafReader pr = new ParallelLeafReader(true, new LeafReader[] { ir1 }, new LeafReader[] { ir1 });
        ir1.Dispose();
        // should already be closed because inner reader is closed!
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            pr.GetStoredFields().GetDocument(0);
        });
        // noop:
        pr.Dispose();
        dir1.Dispose();
    }

    public virtual void TestIncompatibleIndexes()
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
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        LeafReader ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2));
        // indexes don't have the same number of documents
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelLeafReader(ir1, ir2);
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelLeafReader(Random().NextBoolean(), new LeafReader[] { ir1, ir2 }, new LeafReader[] { ir1, ir2 });
        });
        // check RefCounts
        AssertEquals(1, ir1.RefCount);
        AssertEquals(1, ir2.RefCount);
        ir1.Dispose();
        ir2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestIgnoreStoredFields()
    {
        Directory dir1 = GetDir1(Random());
        Directory dir2 = GetDir2(Random());
        LeafReader ir1 = GetOnlyLeafReader(DirectoryReader.Open(dir1));
        LeafReader ir2 = GetOnlyLeafReader(DirectoryReader.Open(dir2));
        // with overlapping
        ParallelLeafReader pr = new ParallelLeafReader(false, new LeafReader[] { ir1, ir2 }, new LeafReader[] { ir1 });
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f1"]);
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f2"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f3"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f4"]);
        // check that fields are there
        AssertNotNull(pr.GetTerms("f1"));
        AssertNotNull(pr.GetTerms("f2"));
        AssertNotNull(pr.GetTerms("f3"));
        AssertNotNull(pr.GetTerms("f4"));
        pr.Dispose();
        // no stored fields at all
        pr = new ParallelLeafReader(false, new LeafReader[] { ir2 }, new LeafReader[0]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f1"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f2"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f3"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f4"]);
        // check that fields are there
        AssertNull(pr.GetTerms("f1"));
        AssertNull(pr.GetTerms("f2"));
        AssertNotNull(pr.GetTerms("f3"));
        AssertNotNull(pr.GetTerms("f4"));
        pr.Dispose();
        // without overlapping
        pr = new ParallelLeafReader(true, new LeafReader[] { ir2 }, new LeafReader[] { ir1 });
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f1"]);
        AssertEquals("v1", pr.GetStoredFields().GetDocument(0)["f2"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f3"]);
        AssertNull(pr.GetStoredFields().GetDocument(0)["f4"]);
        // check that fields are there
        AssertNull(pr.GetTerms("f1"));
        AssertNull(pr.GetTerms("f2"));
        AssertNotNull(pr.GetTerms("f3"));
        AssertNotNull(pr.GetTerms("f4"));
        pr.Dispose();
        // no main readers
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelLeafReader(true, new LeafReader[0], new LeafReader[] { ir1 });
        });
        dir1.Dispose();
        dir2.Dispose();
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
    private IndexSearcher Single(Random random)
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
        w.Dispose();
        DirectoryReader ir = DirectoryReader.Open(dir);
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

    private Directory GetDir1(Random random)
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.MergePolicy = new LogDocMergePolicy();
        IndexWriter w1 = new IndexWriter(dir1, conf);
        Document d1 = new Document();
        d1.Add(NewTextField("f1", "v1", Field.Store.Yes));
        d1.Add(NewTextField("f2", "v1", Field.Store.Yes));
        w1.AddDocument(d1);
        Document d2 = new Document();
        d2.Add(NewTextField("f1", "v2", Field.Store.Yes));
        d2.Add(NewTextField("f2", "v2", Field.Store.Yes));
        w1.AddDocument(d2);
        w1.ForceMerge(1);
        w1.Dispose();
        return dir1;
    }

    private Directory GetDir2(Random random)
    {
        Directory dir2 = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.MergePolicy = new LogDocMergePolicy();
        IndexWriter w2 = new IndexWriter(dir2, conf);
        Document d3 = new Document();
        d3.Add(NewTextField("f3", "v1", Field.Store.Yes));
        d3.Add(NewTextField("f4", "v1", Field.Store.Yes));
        w2.AddDocument(d3);
        Document d4 = new Document();
        d4.Add(NewTextField("f3", "v2", Field.Store.Yes));
        d4.Add(NewTextField("f4", "v2", Field.Store.Yes));
        w2.AddDocument(d4);
        w2.ForceMerge(1);
        w2.Dispose();
        return dir2;
    }

    // not ok to have one leaf w/ index sort and another with a different index sort
    public virtual void TestWithIndexSort1()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.IndexSort = new Sort(new SortField("foo", SortFieldType.Int));
        IndexWriter w1 = new IndexWriter(dir1, iwc1);
        w1.AddDocument(new Document());
        w1.Commit();
        w1.AddDocument(new Document());
        w1.ForceMerge(1);
        w1.Dispose();
        IndexReader r1 = DirectoryReader.Open(dir1);
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.IndexSort = new Sort(new SortField("bar", SortFieldType.Int));
        IndexWriter w2 = new IndexWriter(dir2, iwc2);
        w2.AddDocument(new Document());
        w2.Commit();
        w2.AddDocument(new Document());
        w2.ForceMerge(1);
        w2.Dispose();
        IndexReader r2 = DirectoryReader.Open(dir2);
        string message = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ParallelLeafReader(GetOnlyLeafReader(r1), GetOnlyLeafReader(r2));
        }).GetMessage();
        AssertEquals("cannot combine LeafReaders that have different index sorts: saw both sort=<int: \"foo\"> and <int: \"bar\">", message);
        IOUtils.Dispose(r1, dir1, r2, dir2);
    }

    // ok to have one leaf w/ index sort and the other with no sort
    public virtual void TestWithIndexSort2()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.IndexSort = new Sort(new SortField("foo", SortFieldType.Int));
        IndexWriter w1 = new IndexWriter(dir1, iwc1);
        w1.AddDocument(new Document());
        w1.Commit();
        w1.AddDocument(new Document());
        w1.ForceMerge(1);
        w1.Dispose();
        IndexReader r1 = DirectoryReader.Open(dir1);
        Directory dir2 = NewDirectory();
        IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w2 = new IndexWriter(dir2, iwc2);
        w2.AddDocument(new Document());
        w2.AddDocument(new Document());
        w2.Dispose();
        IndexReader r2 = DirectoryReader.Open(dir2);
        new ParallelLeafReader(false, GetOnlyLeafReader(r1), GetOnlyLeafReader(r2)).Dispose();
        new ParallelLeafReader(false, GetOnlyLeafReader(r2), GetOnlyLeafReader(r1)).Dispose();
        IOUtils.Dispose(r1, dir1, r2, dir2);
    }

    public virtual void TestWithDocValuesUpdates()
    {
        Directory dir1 = NewDirectory();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w1 = new IndexWriter(dir1, iwc1);
        Document d = new Document();
        d.Add(NewTextField("name", "billy", Field.Store.No));
        d.Add(new NumericDocValuesField("age", 21));
        w1.AddDocument(d);
        w1.Commit();
        w1.UpdateNumericDocValue(new Term("name", "billy"), "age", 22);
        w1.Dispose();
        IndexReader r1 = DirectoryReader.Open(dir1);
        LeafReader lr = new ParallelLeafReader(false, GetOnlyLeafReader(r1));
        NumericDocValues dv = lr.GetNumericDocValues("age");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(22, dv.LongValue);
        AssertEquals(1, lr.FieldInfos.GetFieldInfo("age").DocValuesGen);
        IOUtils.Dispose(lr, r1, dir1);
    }
}
