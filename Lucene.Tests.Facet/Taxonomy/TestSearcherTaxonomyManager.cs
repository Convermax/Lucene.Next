using Lucene.Documents;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using SearcherAndTaxonomy = Lucene.Facet.Taxonomy.SearcherTaxonomyManager.SearcherAndTaxonomy;

namespace Lucene.Facet.Taxonomy;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestSearcherTaxonomyManager : FacetTestCase
{
    private class IndexerThread : ThreadWrapper
    {
        private IndexWriter w;
        private FacetsConfig config;
        private ITaxonomyWriter tw;
        private ReferenceManager<SearcherAndTaxonomy> mgr;
        private int ordLimit;
        private AtomicBoolean stop;

        public IndexerThread(IndexWriter w, FacetsConfig config, ITaxonomyWriter tw, ReferenceManager<SearcherAndTaxonomy> mgr, int ordLimit, AtomicBoolean stop)
        {
            this.w = w;
            this.config = config;
            this.tw = tw;
            this.mgr = mgr;
            this.ordLimit = ordLimit;
            this.stop = stop;
        }

        public override void Run()
        {
            try
            {
                HashSet<string> seen = new HashSet<string>();
                IList<string> paths = new List<string>();
                while (true)
                {
                    Document doc = new Document();
                    int numPaths = TestUtil.NextInt(Random(), 1, 5);
                    for (int i = 0; i < numPaths; i++)
                    {
                        string path;
                        if (!paths.IsEmpty() && Random().NextInt(5) != 4)
                        {
                            // Use previous path
                            path = paths[Random().NextInt(paths.Count)];
                        }
                        else
                        {
                            // Create new path
                            path = null;
                            while (true)
                            {
                                path = TestUtil.RandomRealisticUnicodeString(Random());
                                if (path.Length != 0 && !seen.Contains(path))
                                {
                                    seen.Add(path);
                                    paths.Add(path);
                                    break;
                                }
                            }
                        }

                        doc.Add(new FacetField("field", path));
                    }

                    try
                    {
                        w.AddDocument(config.Build(tw, doc));
                        if (mgr != null && Random().NextDouble() < 0.02)
                        {
                            w.Commit();
                            tw.Commit();
                            mgr.MaybeRefresh();
                        }
                    }
                    catch (IOException ioe)
                    {
                        throw new Exception(ioe.Message, ioe);
                    }

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TW size=" + tw.Size + " vs " + ordLimit);
                    }

                    if (tw.Size >= ordLimit)
                    {
                        break;
                    }
                }
            }
            finally
            {
                stop.Set(true);
            }
        }
    }

    // TODO: incredibly slow (maybe due to sleeping?)
    [Nightly]
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestNRT()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // Don't allow tiny maxBufferedDocs; it can make this
        // test too slow:
        iwc.MaxBufferedDocs = Math.Max(500, iwc.MaxBufferedDocs);

        // MockRandom/AlcololicMergePolicy are too slow:
        TieredMergePolicy tmp = new TieredMergePolicy();
        tmp.FloorSegmentMB = .001;
        iwc.MergePolicy = tmp;
        IndexWriter w = new IndexWriter(dir, iwc);
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);
        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("field", true);
        AtomicBoolean stop = new AtomicBoolean();

        // How many unique facets to index before stopping:
        int ordLimit = TestNightly ? 100000 : 6000;

        ThreadWrapper indexer = new IndexerThread(w, config, tw, null, ordLimit, stop);
        SearcherTaxonomyManager mgr = new SearcherTaxonomyManager(w, true, null, tw);

        ThreadWrapper reopener = new AnonymousThread(stop, mgr);

        reopener.Name = "reopener";
        reopener.Start();

        indexer.Name = "indexer";
        indexer.Start();

        try
        {
            while (!stop.Get())
            {
                SearcherAndTaxonomy pair = mgr.Acquire();
                try
                {
                    // System.out.println("search maxOrd=" + pair.taxonomyReader.getSize());
                    FacetsCollector sfc = pair.Searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
                    Facets facets = GetTaxonomyFacetCounts(pair.TaxonomyReader, config, sfc);
                    FacetResult result = facets.GetTopChildren(10, "field");
                    if (pair.Searcher.IndexReader.NumDocs > 0)
                    {
                        // System.out.println(pair.taxonomyReader.getSize());
                        AssertTrue(result.ChildCount > 0);
                        AssertTrue(result.LabelValues.Length > 0);
                    }

                    // if (VERBOSE) {
                    // System.out.println("TEST: facets=" + FacetTestUtils.toString(results.get(0)));
                    // }
                }
                finally
                {
                    mgr.Release(pair);
                }
            }
        }
        finally
        {
            indexer.Join();
            reopener.Join();
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now stop");
        }

        w.Dispose();
        IOUtils.Dispose(mgr, tw, taxoDir, dir);
    }

    private sealed class AnonymousThread(AtomicBoolean stop, SearcherTaxonomyManager mgr) : ThreadWrapper
    {
        [SuppressForbidden(reason: "Thread sleep")]
        public override void Run()
        {
            while (!stop.Get())
            {
                try
                {
                    // Sleep for up to 20 msec:
                    Thread.Sleep(Random().NextInt(20));

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: reopen");
                    }

                    mgr.MaybeRefresh();

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: reopen done");
                    }
                }
                catch (Exception ioe)
                {
                    throw new Exception(ioe.Message, ioe);
                }
            }
        }
    }

    public virtual void TestDirectory()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriter w = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);
        // first empty commit
        w.Commit();
        tw.Commit();
        SearcherTaxonomyManager mgr = new SearcherTaxonomyManager(indexDir, taxoDir, null);
        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("field", true);
        AtomicBoolean stop = new AtomicBoolean();

        // How many unique facets to index before stopping:
        int ordLimit = TestNightly ? 100000 : 100;

        ThreadWrapper indexer = new IndexerThread(w, config, tw, mgr, ordLimit, stop);
        indexer.Start();

        try
        {
            while (!stop.Get())
            {
                SearcherAndTaxonomy pair = mgr.Acquire();
                try
                {
                    // System.out.println("search maxOrd=" + pair.taxonomyReader.getSize());
                    FacetsCollector sfc = pair.Searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
                    Facets facets = GetTaxonomyFacetCounts(pair.TaxonomyReader, config, sfc);
                    FacetResult result = facets.GetTopChildren(10, "field");
                    if (pair.Searcher.IndexReader.NumDocs > 0)
                    {
                        // System.out.println(pair.taxonomyReader.getSize());
                        AssertTrue(result.ChildCount > 0);
                        AssertTrue(result.LabelValues.Length > 0);
                    }

                    // if (VERBOSE) {
                    // System.out.println("TEST: facets=" + FacetTestUtils.toString(results.get(0)));
                    // }
                }
                finally
                {
                    mgr.Release(pair);
                }
            }
        }
        finally
        {
            indexer.Join();
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: now stop");
        }

        w.Dispose();
        IOUtils.Dispose(mgr, tw, taxoDir, indexDir);
    }

    public virtual void TestReplaceTaxonomyNRT()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);

        Directory taxoDir2 = NewDirectory();
        DirectoryTaxonomyWriter tw2 = new DirectoryTaxonomyWriter(taxoDir2);
        tw2.Dispose();

        SearcherTaxonomyManager mgr = new SearcherTaxonomyManager(w, true, null, tw);
        w.AddDocument(new Document());
        tw.ReplaceTaxonomy(taxoDir2);
        taxoDir2.Dispose();

        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => mgr.MaybeRefresh());

        w.Dispose();
        IOUtils.Dispose(mgr, tw, taxoDir, dir);
    }

    public virtual void TestReplaceTaxonomyDirectory()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriter w = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);
        w.Commit();
        tw.Commit();

        Directory taxoDir2 = NewDirectory();
        DirectoryTaxonomyWriter tw2 = new DirectoryTaxonomyWriter(taxoDir2);
        tw2.AddCategory(new FacetLabel("a", "b"));
        tw2.Dispose();

        SearcherTaxonomyManager mgr = new SearcherTaxonomyManager(indexDir, taxoDir, null);
        SearcherAndTaxonomy pair = mgr.Acquire();
        try
        {
            AssertEquals(1, pair.TaxonomyReader.Size);
        }
        finally
        {
            mgr.Release(pair);
        }

        w.AddDocument(new Document());
        tw.ReplaceTaxonomy(taxoDir2);
        taxoDir2.Dispose();
        w.Commit();
        tw.Commit();

        mgr.MaybeRefresh();
        pair = mgr.Acquire();
        try
        {
            AssertEquals(3, pair.TaxonomyReader.Size);
        }
        finally
        {
            mgr.Release(pair);
        }

        w.Dispose();
        IOUtils.Dispose(mgr, tw, taxoDir, indexDir);
    }

    public virtual void TestExceptionDuringRefresh()
    {
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();

        IndexWriter w = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);
        w.Commit();
        tw.Commit();

        SearcherTaxonomyManager mgr = new SearcherTaxonomyManager(indexDir, taxoDir, null);

        tw.AddCategory(new FacetLabel("a", "b"));
        w.AddDocument(new Document());

        tw.Commit();
        w.Commit();

        // intentionally corrupt the taxo index:
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(taxoDir);
        taxoDir.DeleteFile(infos.SegmentsFileName);
        ExpectThrows<IndexNotFoundException>(typeof(IndexNotFoundException), mgr.MaybeRefreshBlocking);
        IOUtils.Dispose(w, tw, mgr, indexDir, taxoDir);
    }

    /// <summary>
    /// Returns the first commit with generation higher than current reader commit
    /// </summary>
    public class NextCommitSelector : IRefreshCommitSupplier
    {
        public virtual IndexCommit GetSearcherRefreshCommit(DirectoryReader reader)
        {
            IList<IndexCommit> commits = DirectoryReader.ListCommits(reader.Directory);
            IndexCommit current = reader.IndexCommit;
            for (int i = 0; i < commits.Count; i++)
            {
                IndexCommit commit = commits[i];
                if (commit.Generation > current.Generation)
                {
                    return commit;
                }
            }
            // we're already on latest commit
            return null;
        }
    }

    public virtual void TestStepWiseCommitRefresh()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.IndexDeletionPolicy = NoDeletionPolicy.Instance;
        IndexWriter w = new IndexWriter(dir, iwc);
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir);
        int docId = 0;
        // create initial commit
        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("docId", "doc-" + docId++, Field.Store.Yes));
            w.AddDocument(doc);
        }

        w.Commit();
        tw.Commit();

        int colorIndex = 0;
        string[] colors = new string[] { "red", "green", "blue", "yellow" };
        FacetsConfig config = new FacetsConfig();
        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        SearcherTaxonomyManager sat = new SearcherTaxonomyManager(DirectoryReader.Open(dir), taxoReader, null, new NextCommitSelector());
        int numCommits = 5;
        for (int i = 0; i < numCommits; i++)
        {
            for (int j = 0; j < 20; j++)
            {
                Document doc = new Document();
                doc.Add(NewStringField("docId", "doc-" + docId++, Field.Store.Yes));
                doc.Add(new FacetField("Color", colors[colorIndex++ % colors.Length]));
                doc = config.Build(tw, doc);
                w.AddDocument(doc);
            }

            w.Commit();
            tw.Commit();
        }

        // maybeRefresh only refreshes on the next incremental commit
        // so it takes us numCommits to get to latest
        int stepsToCurrent = 0;
        while (sat.IsSearcherCurrent() == false)
        {
            long oldGen = sat.GetSearcherCommitGeneration();
            sat.MaybeRefreshBlocking();
            long newGen = sat.GetSearcherCommitGeneration();
            AssertEquals(newGen, oldGen + 1);
            stepsToCurrent++;
            AssertTrue(sat.IsTaxonomyCurrent);
        }

        AssertEquals(numCommits, stepsToCurrent);
        sat.Dispose();
        w.Dispose();
        tw.Dispose();
        dir.Dispose();
        taxoDir.Dispose();
    }
}
