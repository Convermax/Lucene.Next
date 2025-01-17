using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Search;
public class TestIndexSearcher : LuceneTestCase
{
    internal Lucene.Store.Directory dir;
    internal IndexReader reader;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Random random = Random();
        for (int i = 0; i < 100; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.NO));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.NO));
            doc.Add(new SortedDocValuesField("field2", NewBytesRef(Convert.ToString(i % 2 == 0))));
            iw.AddDocument(doc);
            if (random.NextBoolean())
            {
                iw.Commit();
            }
        }

        reader = iw.GetReader();
        iw.Dispose();
    }

    public override void TearDown()
    {
        base.TearDown();
        IOUtils.Dispose(reader, dir);
    }

    // should not throw exception
    public virtual void TestHugeN()
    {
        ExecutorService service = new ThreadPoolExecutor(4, 4, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue(), new NamedThreadFactory("TestIndexSearcher"));
        IndexSearcher[] searchers = new IndexSearcher[]
        {
            new IndexSearcher(reader),
            new IndexSearcher(reader, service)
        };
        Query[] queries = new Query[]
        {
            MatchAllDocsQuery.INSTANCE,
            new TermQuery(new Term("field", "1"))
        };
        Sort[] sorts = new Sort[]
        {
            null,
            new Sort(new SortField("field2", SortField.Type.STRING))
        };
        ScoreDoc[] afters = new ScoreDoc[]
        {
            null,
            new FieldDoc(0, 0F, new object[] { NewBytesRef("boo!") })
        };
        foreach (IndexSearcher searcher in searchers)
        {
            foreach (ScoreDoc after in afters)
            {
                foreach (Query query in queries)
                {
                    foreach (Sort sort in sorts)
                    {
                        searcher.Search(query, int.MaxValue);
                        searcher.SearchAfter(after, query, int.MaxValue);
                        if (sort != null)
                        {
                            searcher.Search(query, int.MaxValue, sort);
                            searcher.Search(query, int.MaxValue, sort, true);
                            searcher.Search(query, int.MaxValue, sort, false);
                            searcher.SearchAfter(after, query, int.MaxValue, sort);
                            searcher.SearchAfter(after, query, int.MaxValue, sort, true);
                            searcher.SearchAfter(after, query, int.MaxValue, sort, false);
                        }
                    }
                }
            }
        }

        TestUtil.ShutdownExecutorService(service);
    }

    public virtual void TestSearchAfterPassedMaxDoc()
    {
        // LUCENE-5128: ensure we get a meaningful message if searchAfter exceeds maxDoc
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Lucene.Document.Document());
        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = new IndexSearcher(r);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            s.SearchAfter(new ScoreDoc(r.MaxDoc(), 0.54F), MatchAllDocsQuery.INSTANCE, 10);
        }));
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextBoolean())
            {
                doc.Add(new StringField("foo", "bar", Field.Store.NO));
            }

            if (Random().NextBoolean())
            {
                doc.Add(new StringField("foo", "baz", Field.Store.NO));
            }

            if (Rarely())
            {
                doc.Add(new StringField("delete", "yes", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        foreach (bool delete in new bool[]
        {
            false,
            true
        }

        )
        {
            if (delete)
            {
                w.DeleteDocuments(new Term("delete", "yes"));
            }

            IndexReader reader = w.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            // Test multiple queries, some of them are optimized by IndexSearcher.count()
            foreach (Query query in DummyArrays.AsList(MatchAllDocsQuery.INSTANCE, MatchNoDocsQuery.INSTANCE, new TermQuery(new Term("foo", "bar")), new ConstantScoreQuery(new TermQuery(new Term("foo", "baz"))), new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build()))
            {
                AssertEquals(searcher.Count(query), searcher.Search(query, 1).totalHits.value);
            }

            reader.Dispose();
        }

        IOUtils.Dispose(w, dir);
    }

    public virtual void TestGetQueryCache()
    {
        IndexSearcher searcher = new IndexSearcher(new MultiReader());
        AssertEquals(IndexSearcher.GetDefaultQueryCache(), searcher.GetQueryCache());
        QueryCache dummyCache = new AnonymousQueryCache();
        searcher.SetQueryCache(dummyCache);
        AssertEquals(dummyCache, searcher.GetQueryCache());
        IndexSearcher.SetDefaultQueryCache(dummyCache);
        searcher = new IndexSearcher(new MultiReader());
        AssertEquals(dummyCache, searcher.GetQueryCache());
        searcher.SetQueryCache(null);
        AssertNull(searcher.GetQueryCache());
        IndexSearcher.SetDefaultQueryCache(null);
        searcher = new IndexSearcher(new MultiReader());
        AssertNull(searcher.GetQueryCache());
    }

    private sealed class AnonymousQueryCache : QueryCache
    {
        public Weight DoCache(Weight weight, QueryCachingPolicy policy)
        {
            return weight;
        }
    }

    public virtual void TestGetQueryCachingPolicy()
    {
        IndexSearcher searcher = new IndexSearcher(new MultiReader());
        AssertEquals(IndexSearcher.GetDefaultQueryCachingPolicy(), searcher.GetQueryCachingPolicy());
        QueryCachingPolicy dummyPolicy = new AnonymousQueryCachingPolicy();
        searcher.SetQueryCachingPolicy(dummyPolicy);
        AssertEquals(dummyPolicy, searcher.GetQueryCachingPolicy());
        IndexSearcher.SetDefaultQueryCachingPolicy(dummyPolicy);
        searcher = new IndexSearcher(new MultiReader());
        AssertEquals(dummyPolicy, searcher.GetQueryCachingPolicy());
    }

    private sealed class AnonymousQueryCachingPolicy : QueryCachingPolicy
    {
        public bool ShouldCache(Query query)
        {
            return false;
        }

        public void OnUse(Query query)
        {
        }
    }

    public virtual void TestGetSlicesNoLeavesNoExecutor()
    {
        IndexSearcher.LeafSlice[] slices = new IndexSearcher(new MultiReader()).GetSlices();
        AssertEquals(0, slices.Length);
    }

    public virtual void TestGetSlicesNoLeavesWithExecutor()
    {
        IndexSearcher.LeafSlice[] slices = new IndexSearcher(new MultiReader(), WrapperUtils.Create((Runnable v)=> v())).GetSlices();
        AssertEquals(0, slices.Length);
    }

    public virtual void TestGetSlices()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 10; i++)
        {
            w.AddDocument(new Lucene.Document.Document());
            // manually flush, so we get to create multiple segments almost all the times, as well as
            // multiple slices
            w.Flush();
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        {
            // without executor
            IndexSearcher.LeafSlice[] slices = new IndexSearcher(r).GetSlices();
            AssertEquals(1, slices.Length);
            AssertEquals(r.Leaves().Count, slices[0].partitions.Length);
        }

        {
            // force creation of multiple slices, and provide an executor
            IndexSearcher searcher = new AnonymousIndexSearcher(r, WrapperUtils.Create((Runnable v) => v()));
            IndexSearcher.LeafSlice[] slices = searcher.GetSlices();
            foreach (IndexSearcher.LeafSlice slice in slices)
            {
                AssertEquals(1, slice.partitions.Length);
            }

            AssertEquals(r.Leaves().Count, slices.Length);
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public AnonymousIndexSearcher(IndexReader r, Executor executor) : base(r, executor)
        {
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            return Slices(leaves, 1, 1, false);
        }
    }

    public virtual void TestSlicesOffloadedToTheExecutor()
    {
        IList<LeafReaderContext> leaves = reader.Leaves();
        AtomicInt32 numExecutions = new AtomicInt32(0);
        IndexSearcher searcher = new AnonymousIndexSearcher1(reader, WrapperUtils.Create((task) =>
        {
            numExecutions.IncrementAndGet();
            task();
        }));
        searcher.Search(MatchAllDocsQuery.INSTANCE, 10);
        AssertEquals(leaves.Count - 1, numExecutions.Get());
    }

    private sealed class AnonymousIndexSearcher1 : IndexSearcher
    {
        public AnonymousIndexSearcher1(IndexReader r, Executor executor) : base(r, executor)
        {
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            List<LeafSlice> slices = new List<LeafSlice>();
            foreach (LeafReaderContext ctx in leaves)
            {
                slices.Add(new LeafSlice(Collections.SingletonList(LeafReaderContextPartition.CreateForEntireSegment(ctx))));
            }

            return slices.ToArray<LeafSlice[]>();
        }
    }

    public virtual void TestNullExecutorNonNullTaskExecutor()
    {
        IndexSearcher indexSearcher = new IndexSearcher(reader);
        AssertNotNull(indexSearcher.GetTaskExecutor());
    }

    public virtual void TestSegmentPartitionsSameSlice()
    {
        IndexSearcher indexSearcher = new AnonymousIndexSearcher2(reader, WrapperUtils.Create((Runnable v) => v()));
        AssumeTrue("Needs at least 2 docs in the same segment", indexSearcher.leafContexts.Stream().AllMatch(((ctx) => ctx.Reader().MaxDoc() > 1)));
        InvalidOperationException e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => indexSearcher.GetSlices());
        AssertEquals("The same slice targets multiple leaf partitions of the same leaf reader context. A physical segment should rather get partitioned to be searched concurrently from as many slices as the number of leaf partitions it is split into.", e.GetMessage());
    }

    private sealed class AnonymousIndexSearcher2 : IndexSearcher
    {
        public AnonymousIndexSearcher2(IndexReader r, Executor executor) : base(r, executor)
        {
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            IList<LeafSlice> slices = new List<LeafSlice>();
            foreach (LeafReaderContext ctx in leaves)
            {
                slices.Add(new LeafSlice(new List<LeafReaderContextPartition>(ListUtils.Of(LeafReaderContextPartition.CreateFromAndTo(ctx, 0, 1), LeafReaderContextPartition.CreateFromAndTo(ctx, 1, ctx.Reader().MaxDoc())))));
            }

            return slices.ToArray<LeafSlice[]>();
        }
    }
}