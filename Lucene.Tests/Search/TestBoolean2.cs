using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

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
    private static int NumFillerDocs;
    /// <summary>
    /// num of empty docs injected prior to the first doc in the (main) index
    /// </summary>
    private static int PreFillerDocs;
    /// <summary>
    /// num "extra" docs containing value in "field2" added to the "big" clone of the index
    /// </summary>
    private static readonly int NumExtraDocs = 6000;
    public static readonly string field = "field";
    private static Directory directory;
    private static Directory singleSegmentDirectory;
    private static Directory dir2;
    private static int mulFactor;
    private static Directory CopyOf(Directory dir)
    {
        Directory copy = NewFSDirectory(CreateTempDir());
        foreach (string name in dir.ListAll())
        {
            if (name.StartsWith("extra"))
            {
                continue;
            }

            copy.CopyFrom(dir, name, name, IOContext.Default);
            copy.Sync(Collections.Singleton(name));
        }

        return copy;
    }

    public TestBoolean2()
    {
        // in some runs, test immediate adjacency of matches - in others, force a full bucket gap
        // between docs
        NumFillerDocs = Random().NextBoolean() ? 0 : BooleanScorer.Size;
        PreFillerDocs = TestUtil.NextInt(Random(), 0, NumFillerDocs / 2);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: NUM_FILLER_DOCS=" + NumFillerDocs + " PRE_FILLER_DOCS=" + PreFillerDocs);
        }

        if (NumFillerDocs * PreFillerDocs > 100000)
        {
            directory = NewFSDirectory(CreateTempDir());
        }
        else
        {
            directory = NewDirectory();
        }

        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // randomized codecs are sometimes too costly for this test:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        // we'll make a ton of docs, disable store/norms/vectors
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.SetOmitNorms(true);
        Document doc = new Document();
        for (int filler = 0; filler < PreFillerDocs; filler++)
        {
            writer.AddDocument(doc);
        }

        for (int i = 0; i < docFields.Length; i++)
        {
            doc.Add(new Field(field, docFields[i], ft));
            writer.AddDocument(doc);
            doc = new Document();
            for (int filler = 0; filler < NumFillerDocs; filler++)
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
        if (NumFillerDocs * PreFillerDocs > 100000)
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

            singleSegmentDirectory.CopyFrom(directory, fileName, fileName, IOContext.Default);
            singleSegmentDirectory.Sync(Collections.Singleton(fileName));
        }

        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // randomized codecs are sometimes too costly for this test:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        iwc.SetMergePolicy(NewLogMergePolicy());
        using (IndexWriter subw = new IndexWriter(singleSegmentDirectory, iwc))
        {
            subw.ForceMerge(1, true);
        }

        singleSegmentReader = DirectoryReader.Open(singleSegmentDirectory);
        singleSegmentSearcher = NewSearcher(singleSegmentReader);
        singleSegmentSearcher.SetSimilarity(searcher.GetSimilarity());
        // Make big index
        dir2 = CopyOf(directory);
        // First multiply small test index:
        mulFactor = 1;
        int docCount = 0;
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: now copy index...");
        }

        do
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: cycle...");
            }

            Directory copy = CopyOf(dir2);
            iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            // randomized codecs are sometimes too costly for this test:
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            RandomIndexWriter subw = new RandomIndexWriter(Random(), dir2, iwc);
            subw.AddIndexes(copy);
            copy.Dispose();
            docCount = subw.GetDocStats().maxDoc;
            subw.Dispose();
            mulFactor *= 2;
        }
        while (docCount < 3000 * NumFillerDocs);
        iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000));
        // randomized codecs are sometimes too costly for this test:
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir2, iwc);
        doc = new Document();
        doc.Add(new Field("field2", "xxx", ft));
        for (int i = 0; i < NumExtraDocs / 2; i++)
        {
            w.AddDocument(doc);
        }

        doc = new Document();
        doc.Add(new Field("field2", "big bad bug", ft));
        for (int i = 0; i < NumExtraDocs / 2; i++)
        {
            w.AddDocument(doc);
        }

        reader = w.GetReader();
        bigSearcher = NewSearcher(reader);
        w.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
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
        if (0 < NumFillerDocs)
        {
            expDocNrs = ArrayUtil.CopyArray(expDocNrs);
            for (int i = 0; i < expDocNrs.Length; i++)
            {
                expDocNrs[i] = PreFillerDocs + ((NumFillerDocs + 1) * expDocNrs[i]);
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
        AssertEquals(mulFactor * topDocs.totalHits.value, bigSearcher.Count(query));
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.Must);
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.Should);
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Should);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.Should);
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Should);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.MustNot);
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.MustNot);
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.MustNot);
        query.Add(new TermQuery(new Term(field, "w5")), Occur.MustNot);
        int[] expDocNrs = new[]
        {
            1
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries07()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), Occur.MustNot);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.MustNot);
        query.Add(new TermQuery(new Term(field, "w5")), Occur.MustNot);
        int[] expDocNrs = new int[]
        {
        };
        QueriesTest(query.Build(), expDocNrs);
    }

    public virtual void TestQueries08()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.Should);
        query.Add(new TermQuery(new Term(field, "w5")), Occur.MustNot);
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
        query.Add(new TermQuery(new Term(field, "w3")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "xx")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "w2")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "zz")), Occur.Should);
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
                q1 = RandBoolQuery(new Random(Random().NextInt()), Random().NextBoolean(), level, field, vals, null).Build();
                // Can't sort by relevance since floating point numbers may not quite
                // match up.
                Sort sort = Sort.Indexorder;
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
                q3.Add(q1, Occur.Should);
                q3.Add(new PrefixQuery(new Term("field2", "b")), Occur.Should);
                AssertEquals(mulFactor * topDocs.totalHits.value + NumExtraDocs / 2, bigSearcher.Count(q3.Build()));
                // test diff (randomized) scorers produce the same results on bigSearcher as well
                hits1 = bigSearcher.Search(q1, new TopFieldCollectorManager(sort, mulFactor, 1)).scoreDocs;
                hits2 = bigSearcher.Search(q1, new TopFieldCollectorManager(sort, mulFactor, 1)).scoreDocs;
                CheckHits.CheckEqual(q1, hits1, hits2);
            }
        }
        catch (Exception)
        {
            // For easier debugging
            JavaSystem.Out.Println("failed query: " + q1);
            throw;
        } // System.out.println("Total hits:"+tot);
    }

    // used to set properties or change every BooleanQuery
    // generated from randBoolQuery.
    public interface ICallback
    {
        void PostCreate(BooleanQuery.Builder q);
    }

    // Random rnd is passed in so that the exact same random query may be created
    // more than once.
    public static BooleanQuery.Builder RandBoolQuery(Random rnd, bool allowMust, int level, string field, string[] vals, ICallback cb)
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
            Occur occur;
            if (r < 2)
            {
                occur = Occur.MustNot;
            }
            else if (r < 5)
            {
                if (allowMust)
                {
                    occur = Occur.Must;
                }
                else
                {
                    occur = Occur.Should;
                }
            }
            else
            {
                occur = Occur.Should;
            }

            current.Add(q, occur);
        }

        if (cb != null)
            cb.PostCreate(current);
        return current;
    }
}
