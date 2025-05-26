using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestBoolean2 : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexSearcher singleSegmentSearcher;
    private static IndexSearcher bigSearcher;
    private static IndexReader reader;
    private static IndexReader littleReader;
    private static IndexReader singleSegmentReader;
    /// <summary>
    /// num of empty docs injected between every doc in the (main) index
    /// </summary>
    private static int NUM_FILLER_DOCS;
    /// <summary>
    /// num of empty docs injected prior to the first doc in the (main) index
    /// </summary>
    private static int PRE_FILLER_DOCS;
    /// <summary>
    /// num "extra" docs containing value in "field2" added to the "big" clone of the index
    /// </summary>
    private static readonly int NUM_EXTRA_DOCS = 6000;
    public static readonly string field = "field";
    private static Org.Apache.Lucene.Store.Directory directory;
    private static Org.Apache.Lucene.Store.Directory singleSegmentDirectory;
    private static Org.Apache.Lucene.Store.Directory dir2;
    private static int mulFactor;
    private static Org.Apache.Lucene.Store.Directory CopyOf(Org.Apache.Lucene.Store.Directory dir)
    {
        Org.Apache.Lucene.Store.Directory copy = NewFSDirectory(CreateTempDir());
        foreach (string name in dir.ListAll())
        {
            if (name.StartsWith("extra"))
            {
                continue;
            }

            copy.CopyFrom(dir, name, name, IOContext.DEFAULT);
            copy.Sync(Collections.Singleton(name));
        }

        return copy;
    }

    public static void BeforeClass()
    {
        // in some runs, test immediate adjacency of matches - in others, force a full bucket gap
        // between docs
        NUM_FILLER_DOCS = Random().NextBoolean() ? 0 : BooleanScorer.SIZE;
        PRE_FILLER_DOCS = TestUtil.NextInt(Random(), 0, (NUM_FILLER_DOCS / 2));
        if (VERBOSE)
        {
            System.@out.Println("TEST: NUM_FILLER_DOCS=" + NUM_FILLER_DOCS + " PRE_FILLER_DOCS=" + PRE_FILLER_DOCS);
        }

        if (NUM_FILLER_DOCS * PRE_FILLER_DOCS > 100000)
        {
            directory = NewFSDirectory(CreateTempDir());
        }
        else
        {
            directory = NewDirectory();
        }

        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // randomized codecs are sometimes too costly for this test:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        // we'll make a ton of docs, disable store/norms/vectors
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetOmitNorms(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        for (int filler = 0; filler < PRE_FILLER_DOCS; filler++)
        {
            writer.AddDocument(doc);
        }

        for (int i = 0; i < docFields.Length; i++)
        {
            doc.Add(new Org.Apache.Lucene.Document.Field(field, docFields[i], ft));
            writer.AddDocument(doc);
            doc = new Org.Apache.Lucene.Document.Document();
            for (int filler = 0; filler < NUM_FILLER_DOCS; filler++)
            {
                writer.AddDocument(doc);
            }
        }

        writer.Dispose();
        littleReader = DirectoryReader.Open(directory);
        searcher = NewSearcher(littleReader);
        // this is intentionally using the baseline sim, because it compares against bigSearcher (which
        // uses a random one)
        searcher.SetSimilarity(new ClassicSimilarity());
        // make a copy of our index using a single segment
        if (NUM_FILLER_DOCS * PRE_FILLER_DOCS > 100000)
        {
            singleSegmentDirectory = NewFSDirectory(CreateTempDir());
        }
        else
        {
            singleSegmentDirectory = NewDirectory();
        }

        // TODO: this test does not need to be doing this crazy stuff. please improve it!
        foreach (string fileName in directory.ListAll())
        {
            if (fileName.StartsWith("extra"))
            {
                continue;
            }

            singleSegmentDirectory.CopyFrom(directory, fileName, fileName, IOContext.DEFAULT);
            singleSegmentDirectory.Sync(Collections.Singleton(fileName));
        }

        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // randomized codecs are sometimes too costly for this test:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(singleSegmentDirectory, iwc))
        {
            w.ForceMerge(1, true);
        }

        singleSegmentReader = DirectoryReader.Open(singleSegmentDirectory);
        singleSegmentSearcher = NewSearcher(singleSegmentReader);
        singleSegmentSearcher.SetSimilarity(searcher.GetSimilarity());
        // Make big index
        dir2 = CopyOf(directory);
        // First multiply small test index:
        mulFactor = 1;
        int docCount = 0;
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now copy index...");
        }

        do
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: cycle...");
            }

            Org.Apache.Lucene.Store.Directory copy = CopyOf(dir2);
            iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            // randomized codecs are sometimes too costly for this test:
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir2, iwc);
            w.AddIndexes(copy);
            copy.Dispose();
            docCount = w.GetDocStats().maxDoc;
            w.Dispose();
            mulFactor *= 2;
        }
        while (docCount < 3000 * NUM_FILLER_DOCS);
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000));
        // randomized codecs are sometimes too costly for this test:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir2, iwc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field2", "xxx", ft));
        for (int i = 0; i < NUM_EXTRA_DOCS / 2; i++)
        {
            w.AddDocument(doc);
        }

        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field2", "big bad bug", ft));
        for (int i = 0; i < NUM_EXTRA_DOCS / 2; i++)
        {
            w.AddDocument(doc);
        }

        reader = w.GetReader();
        bigSearcher = NewSearcher(reader);
        w.Dispose();
    }

    public static void AfterClass()
    {
        reader.Dispose();
        littleReader.Dispose();
        singleSegmentReader.Dispose();
        dir2.Dispose();
        directory.Dispose();
        singleSegmentDirectory.Dispose();
        singleSegmentSearcher = null;
        singleSegmentReader = null;
        singleSegmentDirectory = null;
        searcher = null;
        reader = null;
        littleReader = null;
        dir2 = null;
        directory = null;
        bigSearcher = null;
    }

    private static readonly string[] docFields = new[]
    {
        "w1 w2 w3 w4 w5",
        "w1 w3 w2 w3",
        "w1 xx w2 yy w3",
        "w1 w3 xx w2 yy mm"
    };
    public virtual void QueriesTest(Query query, int[] expDocNrs)
    {
        // adjust the expected doc numbers according to our filler docs
        if (0 < NUM_FILLER_DOCS)
        {
            expDocNrs = ArrayUtil.CopyArray(expDocNrs);
            for (int i = 0; i < expDocNrs.Length; i++)
            {
                expDocNrs[i] = PRE_FILLER_DOCS + ((NUM_FILLER_DOCS + 1) * expDocNrs[i]);
            }
        }

        int topDocsToCheck = AtLeast(1000);
        // The asserting searcher will sometimes return the bulk scorer and
        // sometimes return a default impl around the scorer so that we can
        // compare BS1 and BS2
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(topDocsToCheck, int.MaxValue);
        ScoreDoc[] hits1 = searcher.Search(query, collectorManager).scoreDocs;
        collectorManager = new TopScoreDocCollectorManager(topDocsToCheck, int.MaxValue);
        ScoreDoc[] hits2 = searcher.Search(query, collectorManager).scoreDocs;
        CheckHits.CheckHitsQuery(query, hits1, hits2, expDocNrs);
        // Since we have no deleted docs, we should also be able to verify identical matches &
        // scores against an single segment copy of our index
        collectorManager = new TopScoreDocCollectorManager(topDocsToCheck, int.MaxValue);
        TopDocs topDocs = singleSegmentSearcher.Search(query, collectorManager);
        hits2 = topDocs.scoreDocs;
        CheckHits.CheckHitsQuery(query, hits1, hits2, expDocNrs);
        // sanity check expected num matches in bigSearcher
        AssertEquals(mulFactor * topDocs.totalHits.Value(), bigSearcher.Count(query));
        // now check 2 diff scorers from the bigSearcher as well
        collectorManager = new TopScoreDocCollectorManager(topDocsToCheck, int.MaxValue);
        hits1 = bigSearcher.Search(query, collectorManager).scoreDocs;
        collectorManager = new TopScoreDocCollectorManager(topDocsToCheck, int.MaxValue);
        hits2 = bigSearcher.Search(query, collectorManager).scoreDocs;
        // NOTE: just comparing results, not vetting against expDocNrs
        // since we have dups in bigSearcher
        CheckHits.CheckEqual(query, hits1, hits2);
    }

    public virtual void TestQueries01()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.MUST);
        int[] expDocNrs = new[]
        {
            2,
            3
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries02()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.SHOULD);
        int[] expDocNrs = new[]
        {
            2,
            3,
            1,
            0
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries03()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.SHOULD);
        int[] expDocNrs = new[]
        {
            2,
            3,
            1,
            0
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries04()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.MUST_NOT);
        int[] expDocNrs = new[]
        {
            1,
            0
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries05()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.MUST_NOT);
        int[] expDocNrs = new[]
        {
            1,
            0
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries06()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.MUST_NOT);
        query.Add(new TermQuery(new Term(field, "w5")), BooleanClause.Occur.MUST_NOT);
        int[] expDocNrs = new[]
        {
            1
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries07()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST_NOT);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.MUST_NOT);
        query.Add(new TermQuery(new Term(field, "w5")), BooleanClause.Occur.MUST_NOT);
        int[] expDocNrs = new[]
        {
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries08()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(field, "w5")), BooleanClause.Occur.MUST_NOT);
        int[] expDocNrs = new[]
        {
            2,
            3,
            1
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries09()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "xx")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "w2")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "zz")), BooleanClause.Occur.SHOULD);
        int[] expDocNrs = new[]
        {
            2,
            3
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestRandomQueries()
    {
        string[] vals = new[]
        {
            "w1",
            "w2",
            "w3",
            "w4",
            "w5",
            "xx",
            "yy",
            "zzz"
        };
        BooleanQuery q1 = null;
        try
        {
            // increase number of iterations for more complete testing
            int num = AtLeast(3);
            for (int i = 0; i < num; i++)
            {
                int level = Random().NextInt(3);
                q1 = RandBoolQuery(new Random(Random().NextLong()), Random().NextBoolean(), level, field, vals, null).Build();
                // Can't sort by relevance since floating point numbers may not quite
                // match up.
                Sort sort = Sort.INDEXORDER;
                // baseline sim
                QueryUtils.Check(Random(), q1, searcher);
                try
                {
                    // a little hackish, QueryUtils.check is too costly to do on bigSearcher in this loop.
                    // random sim
                    searcher.SetSimilarity(bigSearcher.GetSimilarity());
                    QueryUtils.Check(Random(), q1, searcher);
                }
                finally
                {
                    // restore
                    searcher.SetSimilarity(new ClassicSimilarity());
                }

                // check diff (randomized) scorers (from AssertingSearcher) produce the same results
                ScoreDoc[] hits1 = searcher.Search(q1, new TopFieldCollectorManager(sort, 1000, 1)).scoreDocs;
                TopDocs topDocs = searcher.Search(q1, new TopFieldCollectorManager(sort, 1000, 1));
                ScoreDoc[] hits2 = topDocs.scoreDocs;
                CheckHits.CheckEqual(q1, hits1, hits2);
                BooleanQuery.Builder q3 = new BooleanQuery.Builder();
                q3.Add(q1, BooleanClause.Occur.SHOULD);
                q3.Add(new PrefixQuery(new Term("field2", "b")), BooleanClause.Occur.SHOULD);
                AssertEquals(mulFactor * topDocs.totalHits.Value() + NUM_EXTRA_DOCS / 2, bigSearcher.Count(q3.Build()));
                // test diff (randomized) scorers produce the same results on bigSearcher as well
                hits1 = bigSearcher.Search(q1, new TopFieldCollectorManager(sort, mulFactor, 1)).scoreDocs;
                hits2 = bigSearcher.Search(q1, new TopFieldCollectorManager(sort, mulFactor, 1)).scoreDocs;
                CheckHits.CheckEqual(q1, hits1, hits2);
            }
        }
        catch (Exception e)
        {
            // For easier debugging
            System.@out.Println("failed query: " + q1);
            throw e;
        } // System.out.println("Total hits:"+tot);
    }

    // used to set properties or change every BooleanQuery
    // generated from randBoolQuery.
    public interface Callback
    {
        void PostCreate(BooleanQuery.Builder q);
    }

    // Random rnd is passed in so that the exact same random query may be created
    // more than once.
    public static BooleanQuery.Builder RandBoolQuery(Random rnd, bool allowMust, int level, string field, string[] vals, Callback cb)
    {
        BooleanQuery.Builder current = new BooleanQuery.Builder();
        for (int i = 0; i < rnd.NextInt(vals.Length) + 1; i++)
        {
            // term query
            int qType = 0;
            if (level > 0)
            {
                qType = rnd.NextInt(10);
            }

            Query q;
            if (qType < 3)
            {
                q = new TermQuery(new Term(field, vals[rnd.NextInt(vals.Length)]));
            }
            else if (qType < 4)
            {
                string t1 = vals[rnd.NextInt(vals.Length)];
                string t2 = vals[rnd.NextInt(vals.Length)];
                // slop increases possibility of matching
                q = new PhraseQuery(10, field, t1, t2);
            }
            else if (qType < 7)
            {
                q = new WildcardQuery(new Term(field, "w*"));
            }
            else
            {
                q = RandBoolQuery(rnd, allowMust, level - 1, field, vals, cb).Build();
            }

            int r = rnd.NextInt(10);
            BooleanClause.Occur occur;
            if (r < 2)
            {
                occur = BooleanClause.Occur.MUST_NOT;
            }
            else if (r < 5)
            {
                if (allowMust)
                {
                    occur = BooleanClause.Occur.MUST;
                }
                else
                {
                    occur = BooleanClause.Occur.SHOULD;
                }
            }
            else
            {
                occur = BooleanClause.Occur.SHOULD;
            }

            current.Add(q, occur);
        }

        if (cb != null)
            cb.PostCreate(current);
        return current;
    }
}