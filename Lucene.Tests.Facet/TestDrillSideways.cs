using System.Globalization;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using DrillSidewaysResult = Lucene.Facet.DrillSideways.DrillSidewaysResult;

namespace Lucene.Facet;

public class TestDrillSideways : FacetTestCase
{
    protected virtual DrillSideways GetNewDrillSideways(IndexSearcher searcher, FacetsConfig config, SortedSetDocValuesReaderState state)
    {
        return new DrillSideways(searcher, config, state);
    }

    protected virtual DrillSideways GetNewDrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader)
    {
        return new DrillSideways(searcher, config, taxoReader);
    }

    protected virtual DrillSideways GetNewDrillSidewaysScoreSubdocsAtOnce(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader)
    {
        return new AnonymousDrillSideways(searcher, config, taxoReader);
    }

    private sealed class AnonymousDrillSideways(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader) : DrillSideways(searcher, config, taxoReader)
    {
        protected override bool ScoreSubDocsAtOnce()
        {
            return true;
        }
    }

    protected virtual DrillSideways GetNewDrillSidewaysBuildFacetsResult(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader)
    {
        return new AnonymousDrillSideways1(this, taxoReader, config, searcher);
    }

    private sealed class AnonymousDrillSideways1(TestDrillSideways pclass, TaxonomyReader taxoReader, FacetsConfig config, IndexSearcher searcher) : DrillSideways(searcher, config, taxoReader)
    {
        protected override Facets BuildFacetsResult(FacetsCollector drillDowns, FacetsCollector[] drillSideways, string[] drillSidewaysDims)
        {
            Dictionary<string, Facets> drillSidewaysFacets = new Dictionary<string, Facets>();
            Facets drillDownFacets = pclass.GetTaxonomyFacetCounts(taxoReader, config, drillDowns);
            if (drillSideways != null)
            {
                for (int i = 0; i < drillSideways.Length; i++)
                {
                    drillSidewaysFacets.Put(drillSidewaysDims[i], pclass.GetTaxonomyFacetCounts(taxoReader, config, drillSideways[i]));
                }
            }

            if (drillSidewaysFacets.IsEmpty())
            {
                return drillDownFacets;
            }
            else
            {
                return new MultiFacets(drillSidewaysFacets, drillDownFacets);
            }
        }
    }

    private IndexSearcher GetNewSearcher(IndexReader reader)
    {
        // Do not wrap with an asserting searcher, since DrillSidewaysQuery doesn't
        // implement all the required components like Weight#scorer.
        return NewSearcher(reader, true, false, Concurrency.IntraSegment);
    }

    // See LUCENE-10060:
    public virtual void TestNoCaching()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();

        // Setup some basic test documents:
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.No));
        doc.Add(new SortedDocValuesField("id", new BytesRef("1")));
        doc.Add(new FacetField("Color", "Red"));
        doc.Add(new FacetField("Size", "Small"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.No));
        doc.Add(new SortedDocValuesField("id", new BytesRef("2")));
        doc.Add(new FacetField("Color", "Green"));
        doc.Add(new FacetField("Size", "Small"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "3", Field.Store.No));
        doc.Add(new SortedDocValuesField("id", new BytesRef("3")));
        doc.Add(new FacetField("Color", "Blue"));
        doc.Add(new FacetField("Size", "Small"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "4", Field.Store.No));
        doc.Add(new SortedDocValuesField("id", new BytesRef("4")));
        doc.Add(new FacetField("Color", "Red"));
        doc.Add(new FacetField("Size", "Medium"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "5", Field.Store.No));
        doc.Add(new SortedDocValuesField("id", new BytesRef("5")));
        doc.Add(new FacetField("Color", "Blue"));
        doc.Add(new FacetField("Size", "Medium"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new StringField("id", "6", Field.Store.No));
        doc.Add(new SortedDocValuesField("id", new BytesRef("6")));
        doc.Add(new FacetField("Color", "Blue"));
        doc.Add(new FacetField("Size", "Large"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // Delete a couple documents. We'll want to make sure they don't get counted in binning:
        writer.DeleteDocuments(new Term("id", "4"));
        writer.DeleteDocuments(new Term("id", "6"));

        // Simple DDQ that just filters all results by Color == Blue:
        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("Color", "Blue");

        // Set up an IndexSearcher that will try to cache queries aggressively:
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());
        searcher.QueryCachingPolicy = new AnonymousQueryCachingPolicy();

        // Set up a DS instance for searching:
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);
        DrillSideways ds = GetNewDrillSideways(searcher, config, taxoReader);

        // We'll use a CollectorManager to trigger the trickiest caching behavior:
        SimpleCollectorManager collectorManager = new SimpleCollectorManager(10, Comparer<CollectedResult>.Create((a, b) => string.CompareOrdinal(a.Id, b.Id)), ScoreMode.CompleteNoScores);
        // Make sure our CM produces Collectors that _do not_ need scores to ensure IndexSearcher tries
        // to cache:
        AssertFalse(collectorManager.NewCollector().ScoreMode.NeedsScores);
        // If we incorrectly cache here, the "sideways" FacetsCollectors will get populated with counts
        // for the deleted
        // docs. Make sure they don't:
        DrillSideways.ConcurrentDrillSidewaysResult<IList<DocAndScore>> concurrentResult = ds.Search(ddq, collectorManager);
        AssertEquals(2, concurrentResult.CollectorResult.Count);
        AssertEquals("dim=Color path=[] value=4 childCount=3\n  Blue (2)\n  Red (1)\n  Green (1)\n", concurrentResult.Facets.GetTopChildren(10, "Color").ToString());
        AssertEquals("dim=Size path=[] value=2 childCount=2\n  Small (1)\n  Medium (1)\n", concurrentResult.Facets.GetTopChildren(10, "Size").ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => concurrentResult.Facets.GetTopChildren(0, "Color"));

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    private sealed class AnonymousQueryCachingPolicy() : IQueryCachingPolicy
    {
        public void OnUse(Query query)
        {
        }

        public bool ShouldCache(Query query)
        {
            return true;
        }
    }

    public virtual void TestSidewaysCollectorsAreFinishedWhenCollectionTerminated()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        {
            Document d = new Document();
            d.Add(new TextField("foo", "bar", Field.Store.No));
            w.AddDocument(d);

            d = new Document();
            d.Add(new TextField("foo", "bar", Field.Store.No));
            w.AddDocument(d);

            d = new Document();
            d.Add(new TextField("foo", "baz", Field.Store.No));
            w.AddDocument(d);

            w.ForceMerge(1);

            using (IndexReader r = w.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(r);
                FacetsConfig config = new FacetsConfig();
                DrillDownQuery query = new DrillDownQuery(config, MatchAllDocsQuery.Instance);
                query.Add("foo", new TermQuery(new Term("foo", "bar")));

                ICollectorManager<ICollector, JavaVoid> drillDownCollectorManager = new AnonymousCollectorManager();

                DrillSideways ds = Random().NextBoolean() ? GetNewDrillSidewaysScoreSubdocsAtOnce(searcher, config, (TaxonomyReader)null) : GetNewDrillSideways(searcher, config, (TaxonomyReader)null);
                DrillSideways.Result<JavaVoid, FacetsCollector> result = ds.Search(query, drillDownCollectorManager, ListUtils.Of(new FacetsCollectorManager()));

                // The drill down collector terminates the collection after the first doc, the sideways
                // collector must still be finished so that its matching docs are populated:
                AssertEquals(1, result.DrillSidewaysResults.GetFirst().GetMatchingDocs().Count);
            }
        }
    }

    private sealed class AnonymousCollectorManager() : ICollectorManager<ICollector, JavaVoid>
    {
        public ICollector NewCollector()
        {
            return new AnonymousSimpleCollector();
        }

        private sealed class AnonymousSimpleCollector : Lucene.Search.SimpleCollector
        {
            private int counter = 0;

            public override void Collect(int doc)
            {
                if (++counter > 1)
                {
                    throw new CollectionTerminatedException();
                }
            }

            public override ScoreMode ScoreMode => Lucene.Search.ScoreMode.CompleteNoScores;
        }

        public JavaVoid Reduce(ICollection<ICollector> collectors)
        {
            return null;
        }
    }

    public virtual void TestTimeoutReturnsPartialResults()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        {
            int numDocs = AtLeast(1000);
            for (int i = 0; i < numDocs; i++)
            {
                Document doc = new Document();
                doc.Add(new StringField("dim", i % 2 == 0 ? "a" : "b", Field.Store.No));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);

            using (IndexReader r = w.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(r);
                // exits once the first window of doc IDs was scored
                AtomicInt32 checks = new AtomicInt32();
                searcher.Timeout = () => checks.IncrementAndGet() > 1;
                FacetsConfig config = new FacetsConfig();
                DrillDownQuery query = new DrillDownQuery(config);
                query.Add("dim", new TermQuery(new Term("dim", "a")));
                DrillSideways.Result<FacetsCollector, FacetsCollector> result = new DrillSideways(searcher, config, (TaxonomyReader)null).Search(query, new FacetsCollectorManager(), ListUtils.Of(new FacetsCollectorManager()));

                AssertTrue(searcher.TimedOut);
                // every doc matches the base query, so it is either a hit or a near-miss of the dim
                HashSet<int> scoredDocs = CollectedDocs(result.DrillSidewaysResults.GetFirst());
                int numScoredDocs = scoredDocs.Count;
                AssertTrue(numScoredDocs > 0 && numScoredDocs < r.MaxDoc);
                AssertEquals("a prefix of the doc IDs is scored", Enumerable.Range(0, numScoredDocs).ToHashSet(), scoredDocs);
                HashSet<int> hits = CollectedDocs(result.DrillDownResult);
                AssertFalse(hits.IsEmpty());
                AssertTrue(scoredDocs.ContainsAll(hits));
            }
        }
    }

    public virtual void TestSidewaysLeafCollectorsAreFinishedOncePerPartition()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.Instance)))
        {
            // segments with hits and near-misses, without any match of the dims, and without any match
            // of the base query: there is nothing to score in the latter two
            for (int segment = 0; segment < 3; segment++)
            {
                int numDocs = AtLeast(100);
                for (int i = 0; i < numDocs; i++)
                {
                    Document doc = new Document();
                    if (segment != 2)
                    {
                        doc.Add(new StringField("base", "yes", Field.Store.No));
                    }

                    if (segment != 1)
                    {
                        for (int dim = 0; dim < 2; dim++)
                        {
                            if (Random().NextBoolean())
                            {
                                doc.Add(new StringField("dim" + dim, "yes", Field.Store.No));
                            }
                        }
                    }

                    w.AddDocument(doc);
                }

                w.Commit();
            }

            using (IndexReader r = DirectoryReader.Open(w))
            {
                TaskScheduler executor = TestTaskSchedulers.CreateLimited(4);
                FacetsConfig config = new FacetsConfig();
                DrillDownQuery query = new DrillDownQuery(config, new TermQuery(new Term("base", "yes")));
                query.Add("dim0", new TermQuery(new Term("dim0", "yes")));
                query.Add("dim1", new TermQuery(new Term("dim1", "yes")));
                IndexSearcher searcher = NewPartitionedSearcher(r, executor);
                if (Random().NextBoolean())
                {
                    searcher.Timeout = () => false;
                }

                IList<FinishCountingLeafCollector> leafCollectors = Collections.SynchronizedList(new List<FinishCountingLeafCollector>());
                ICollectorManager<ICollector, JavaVoid> sidewaysCollectorManager = new AnonymousCollectorManager1(leafCollectors);
                new DrillSideways(searcher, config, (TaxonomyReader)null).Search(query, new FacetsCollectorManager(), ListUtils.Of(sidewaysCollectorManager, sidewaysCollectorManager));

                int numPartitions = 0;
                foreach (IndexSearcher.LeafSlice slice in searcher.Slices)
                {
                    numPartitions += slice.Partitions.Length;
                }

                AssertEquals(2 * numPartitions, leafCollectors.Count);
                foreach (FinishCountingLeafCollector leafCollector in leafCollectors)
                {
                    AssertEquals(1, leafCollector.finishCount);
                }
            }
        }
    }

    private sealed class AnonymousCollectorManager1(IList<FinishCountingLeafCollector> leafCollectors) : ICollectorManager<ICollector, JavaVoid>
    {
        public ICollector NewCollector()
        {
            return new AnonymousCollector(leafCollectors);
        }

        private sealed class AnonymousCollector(IList<FinishCountingLeafCollector> leafCollectors) : ICollector
        {
            public ILeafCollector GetLeafCollector(LeafReaderContext context)
            {
                FinishCountingLeafCollector leafCollector = new FinishCountingLeafCollector();
                leafCollectors.Add(leafCollector);
                return leafCollector;
            }

            public ScoreMode ScoreMode => ScoreMode.CompleteNoScores;
        }

        public JavaVoid Reduce(ICollection<ICollector> collectors)
        {
            return null;
        }
    }

    private sealed class FinishCountingLeafCollector : ILeafCollector
    {
        internal int finishCount;

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
        }

        public void Finish()
        {
            finishCount++;
        }
    }

    /// <summary>
    /// Returns a searcher that splits every segment into random partitions that are each a slice.
    /// </summary>
    private static IndexSearcher NewPartitionedSearcher(IndexReader reader, TaskScheduler executor)
    {
        return new AnonymousIndexSearcher(reader, executor);
    }

    private sealed class AnonymousIndexSearcher(IndexReader reader, TaskScheduler executor) : IndexSearcher(reader, executor)
    {
        protected override LeafSlice[] GetSlices(IList<LeafReaderContext> leaves)
        {
            IList<LeafSlice> slices = new List<LeafSlice>();
            foreach (LeafReaderContext leaf in leaves)
            {
                int maxDoc = leaf.Reader.MaxDoc;
                TreeSet<int> bounds = new TreeSet<int>();
                for (int i = Random().NextInt(4); i > 0; i--)
                {
                    bounds.Add(Random().NextInt(maxDoc));
                }

                bounds.Add(maxDoc);
                int from = 0;
                foreach (int to in bounds)
                {
                    if (to > from)
                    {
                        slices.Add(new LeafSlice(ListUtils.Of(LeafReaderContextPartition.CreateFromAndTo(leaf, from, to))));
                        from = to;
                    }
                }
            }

            return slices.ToArray();
        }
    }

    /// <summary>
    /// Returns the doc IDs collected by the given collector, checking that none is collected twice.
    /// </summary>
    private static HashSet<int> CollectedDocs(FacetsCollector collector)
    {
        HashSet<int> docs = new HashSet<int>();
        foreach (FacetsCollector.MatchingDocs matchingDocs in collector.GetMatchingDocs())
        {
            DocIdSetIterator it = matchingDocs.Bits.GetIterator();
            if (it == null)
            {
                continue;
            }

            for (int doc = it.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = it.NextDoc())
            {
                AssertTrue("collected twice: " + doc, docs.Add(matchingDocs.Context.DocBase + doc));
            }
        }

        return docs;
    }

    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Susan"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "7"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Frank"));
        doc.Add(new FacetField("Publish Date", "1999", "5", "5"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());

        // System.out.println("searcher=" + searcher);

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        // Run all the basic test cases with a standard DrillSideways implementation:
        DrillSideways ds = GetNewDrillSideways(searcher, config, taxoReader);
        RunDrillSidewaysTestCases(config, ds);

        // Run all the basic test cases but make sure DS is set to score all sub-docs at once, so
        // we exercise the doc-at-a-time scoring methodology:
        ds = GetNewDrillSidewaysScoreSubdocsAtOnce(searcher, config, taxoReader);
        RunDrillSidewaysTestCases(config, ds);

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    public virtual void TestLeafCollectorSingleFinishCall()
    {
        using (Directory dir = NewDirectory())
        using (Directory taxoDir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        using (DirectoryTaxonomyWriter taxoW = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create))
        {
            FacetsConfig facetsConfig = new FacetsConfig();

            Document d = new Document();
            d.Add(new FacetField("foo", "bar"));
            w.AddDocument(facetsConfig.Build(taxoW, d));

            using (IndexReader r = w.GetReader())
            using (TaxonomyReader taxoR = new DirectoryTaxonomyReader(taxoW))
            {
                IndexSearcher searcher = new DrillSidewaysAssertingIndexSearcher(r);

                Query baseQuery = MatchAllDocsQuery.Instance;
                DrillDownQuery ddq = new DrillDownQuery(facetsConfig, baseQuery);
                ddq.Add("foo", "bar");
                DrillSideways drillSideways = new DrillSideways(searcher, facetsConfig, taxoR);

                // It doesn't really matter what we have our collector manager do here since all we care
                // about for this test are the assertions provided by the "asserting" collectors/leaf
                // collectors, etc. But we have this definition already for other tests and it's easy to
                // use, so we'll use it here and do a little extra checking:
                SimpleCollectorManager cm = new SimpleCollectorManager(10, Comparer<CollectedResult>.Create((a, b) => a.DocAndScore.doc.CompareTo(b.DocAndScore.doc)));

                DrillSideways.ConcurrentDrillSidewaysResult<IList<DocAndScore>> result = drillSideways.Search(ddq, cm);

                AssertEquals(1, result.CollectorResult.Count);
            }
        }
    }

    private void RunDrillSidewaysTestCases(FacetsConfig config, DrillSideways ds)
    {
        //  case: drill-down on a single field; in this
        // case the drill-sideways + drill-down counts ==
        // drill-down of just the query:
        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        DrillSidewaysResult r = ds.Search(null, ddq, 10);
        AssertEquals(2, r.Hits.TotalHits.Value);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());

        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Another simple case: drill-down on single fields
        // but OR of two values
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Bob");
        r = ds.Search(null, ddq, 10);
        AssertEquals(3, r.Hits.TotalHits.Value);
        // Publish Date is only drill-down: Lisa and Bob
        // (drill-down) published twice in 2010 and once in 2012:
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        AssertTrue(r.Facets is MultiFacets);
        IList<FacetResult> allResults = r.Facets.GetAllDims(10);
        AssertEquals(2, allResults.Count);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", allResults[0].ToString());
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n  2012 (1)\n", allResults[1].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> topNDimsResult = r.Facets.GetTopDims(2, 1);
        AssertEquals(2, topNDimsResult.Count);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n", topNDimsResult[0].ToString());
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n", topNDimsResult[1].ToString());

        // test getTopDims(0, 1)
        IList<FacetResult> topDimsResults2 = r.Facets.GetTopDims(0, 1);
        AssertEquals(0, topDimsResults2.Count);

        // test getAllDims(0)
        DrillSidewaysResult finalR1 = r;
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => finalR1.Facets.GetAllDims(0));

        // More interesting case: drill-down on two fields
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Publish Date", "2010");
        r = ds.Search(null, ddq, 10);
        AssertEquals(1, r.Hits.TotalHits.Value);
        // Publish Date is drill-sideways + drill-down: Lisa
        // (drill-down) published once in 2010 and once in 2012:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down:
        // only Lisa & Bob published (once each) in 2010:
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Even more interesting case: drill down on two fields,
        // but one of them is OR
        ddq = new DrillDownQuery(config);

        // Drill down on Lisa or Bob:
        ddq.Add("Author", "Lisa");
        ddq.Add("Publish Date", "2010");
        ddq.Add("Author", "Bob");
        r = ds.Search(null, ddq, 10);
        AssertEquals(2, r.Hits.TotalHits.Value);
        // Publish Date is both drill-sideways + drill-down:
        // Lisa or Bob published twice in 2010 and once in 2012:
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down:
        // only Lisa & Bob published (once each) in 2010:
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Test drilling down on invalid field:
        ddq = new DrillDownQuery(config);
        ddq.Add("Foobar", "Baz");
        r = ds.Search(null, ddq, 10);
        AssertEquals(0, r.Hits.TotalHits.Value);
        AssertNull(r.Facets.GetTopChildren(10, "Publish Date"));
        AssertNull(r.Facets.GetTopChildren(10, "Foobar"));

        // Test drilling down on valid term or'd with invalid term:
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Tom");
        r = ds.Search(null, ddq, 10);
        AssertEquals(2, r.Hits.TotalHits.Value);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // LUCENE-4915: test drilling down on a dimension but
        // NOT facet counting it:
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Tom");
        r = ds.Search(null, ddq, 10);
        AssertEquals(2, r.Hits.TotalHits.Value);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());

        // Test main query gets null scorer:
        ddq = new DrillDownQuery(config, new TermQuery(new Term("foobar", "baz")));
        ddq.Add("Author", "Lisa");
        r = ds.Search(null, ddq, 10);

        AssertEquals(0, r.Hits.TotalHits.Value);
        AssertNull(r.Facets.GetTopChildren(10, "Publish Date"));
        AssertNull(r.Facets.GetTopChildren(10, "Author"));

        // test getTopChildren(0, dim)
        DrillSidewaysResult finalR = r;
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => finalR.Facets.GetTopChildren(0, "Author"));
    }

    public virtual void TestBasicWithCollectorManager()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(NewStringField("content", "foo", Field.Store.No));
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(NewStringField("content", "foo", Field.Store.No));
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(NewStringField("content", "foo", Field.Store.No));
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(NewStringField("content", "bar", Field.Store.No));
        doc.Add(new FacetField("Author", "Susan"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "7"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(NewStringField("content", "bar", Field.Store.No));
        doc.Add(new FacetField("Author", "Frank"));
        doc.Add(new FacetField("Publish Date", "1999", "5", "5"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        DrillSideways ds = GetNewDrillSideways(searcher, config, taxoReader);

        IComparer<CollectedResult> comparator = Comparer<CollectedResult>.Create((a, b) =>
        {
            int cmp = FloatUtils.Compare(b.DocAndScore.score, a.DocAndScore.score); // highest-to-lowest
            if (cmp == 0)
            {
                cmp = a.DocAndScore.doc.CompareTo(b.DocAndScore.doc); // tie-break
            }

            return cmp;
        });

        SimpleCollectorManager manager = new SimpleCollectorManager(10, comparator);

        // case: drill-down on a single field; in this
        // case the drill-sideways + drill-down counts ==
        // drill-down of just the query:
        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        DrillSideways.ConcurrentDrillSidewaysResult<IList<DocAndScore>> r = ds.Search(ddq, manager);
        AssertEquals(2, r.CollectorResult.Count);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());

        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Same simple case, but no baseQuery (pure browse):
        // drill-down on a single field; in this case the
        // drill-sideways + drill-down counts == drill-down of
        // just the query:
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        r = ds.Search(ddq, manager);

        AssertEquals(2, r.CollectorResult.Count);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());

        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Another simple case: drill-down on single fields
        // but OR of two values
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Bob");
        r = ds.Search(ddq, manager);
        AssertEquals(3, r.CollectorResult.Count);
        // Publish Date is only drill-down: Lisa and Bob
        // (drill-down) published twice in 2010 and once in 2012:
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        AssertTrue(r.Facets is MultiFacets);
        IList<FacetResult> allResults = r.Facets.GetAllDims(10);
        AssertEquals(2, allResults.Count);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", allResults[0].ToString());
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n  2012 (1)\n", allResults[1].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> topNDimsResult = r.Facets.GetTopDims(1, 2);
        AssertEquals(1, topNDimsResult.Count);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n", topNDimsResult[0].ToString());

        // test getTopDims(10, 10) and expect same results from getAllDims(10)
        IList<FacetResult> allDimsResults = r.Facets.GetTopDims(10, 10);
        AssertEquals(allResults, allDimsResults);

        // More interesting case: drill-down on two fields
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Publish Date", "2010");
        r = ds.Search(ddq, manager);
        AssertEquals(1, r.CollectorResult.Count);
        // Publish Date is drill-sideways + drill-down: Lisa
        // (drill-down) published once in 2010 and once in 2012:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down:
        // only Lisa & Bob published (once each) in 2010:
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Even more interesting case: drill down on two fields,
        // but one of them is OR
        ddq = new DrillDownQuery(config);

        // Drill down on Lisa or Bob:
        ddq.Add("Author", "Lisa");
        ddq.Add("Publish Date", "2010");
        ddq.Add("Author", "Bob");
        r = ds.Search(ddq, manager);
        AssertEquals(2, r.CollectorResult.Count);
        // Publish Date is both drill-sideways + drill-down:
        // Lisa or Bob published twice in 2010 and once in 2012:
        AssertEquals("dim=Publish Date path=[] value=3 childCount=2\n  2010 (2)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down:
        // only Lisa & Bob published (once each) in 2010:
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Test drilling down on invalid field:
        ddq = new DrillDownQuery(config);
        ddq.Add("Foobar", "Baz");
        r = ds.Search(ddq, manager);
        AssertEquals(0, r.CollectorResult.Count);
        AssertNull(r.Facets.GetTopChildren(10, "Publish Date"));
        AssertNull(r.Facets.GetTopChildren(10, "Foobar"));

        // Test drilling down on valid term or'd with invalid term:
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Tom");
        r = ds.Search(ddq, manager);
        AssertEquals(2, r.CollectorResult.Count);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published twice, and Frank/Susan/Bob
        // published once:
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // LUCENE-4915: test drilling down on a dimension but
        // NOT facet counting it:
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Tom");
        r = ds.Search(ddq, manager);
        AssertEquals(2, r.CollectorResult.Count);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());

        // Test main query gets null scorer:
        ddq = new DrillDownQuery(config, new TermQuery(new Term("foobar", "baz")));
        ddq.Add("Author", "Lisa");
        r = ds.Search(ddq, manager);
        AssertEquals(0, r.CollectorResult.Count);
        AssertNull(r.Facets.GetTopChildren(10, "Publish Date"));
        AssertNull(r.Facets.GetTopChildren(10, "Author"));

        // Test no drill down dims:
        ddq = new DrillDownQuery(config, MatchAllDocsQuery.Instance);
        r = ds.Search(ddq, manager);
        AssertEquals(5, r.CollectorResult.Count);
        AssertEquals("dim=Publish Date path=[] value=5 childCount=3\n  2010 (2)\n  2012 (2)\n  1999 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // Test no drill down dims with null FacetsCollectorManager for the main query:
        ddq = new DrillDownQuery(config, MatchAllDocsQuery.Instance);
        r = new AnonymousDrillSideways2(searcher, config, taxoReader).Search(ddq, manager);
        AssertEquals(5, r.CollectorResult.Count);
        // Expect null facets since we provided a null FacetsCollectorManager
        AssertNull(r.Facets);

        // Test the case where the base query rewrites itself. See LUCENE-9988:
        Query baseQuery = new AnonymousTermQuery();
        ddq = new DrillDownQuery(config, baseQuery);
        ddq.Add("Author", "Lisa");
        r = ds.Search(ddq, manager);
        AssertEquals(2, r.CollectorResult.Count);
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        AssertEquals("dim=Author path=[] value=3 childCount=2\n  Lisa (2)\n  Bob (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    private sealed class AnonymousDrillSideways2(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader) : DrillSideways(searcher, config, taxoReader)
    {
        protected override FacetsCollectorManager CreateDrillDownFacetsCollectorManager()
        {
            return null;
        }
    }

    private sealed class AnonymousTermQuery() : TermQuery(new Term("content", "foo"))
    {
        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            // return a new instance, forcing the DrillDownQuery to also rewrite itself, exposing
            // the bug in LUCENE-9988:
            return new TermQuery(Term);
        }
    }

    public virtual void TestSometimesInvalidDrillDown()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        Document doc = new Document();
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        writer.Commit();

        // 2nd segment has no Author:
        doc = new Document();
        doc.Add(new FacetField("Foobar", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());

        // System.out.println("searcher=" + searcher);

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        DrillSidewaysResult r = GetNewDrillSideways(searcher, config, taxoReader).Search(null, ddq, 10);

        AssertEquals(1, r.Hits.TotalHits.Value);
        // Publish Date is only drill-down, and Lisa published
        // one in 2012 and one in 2010:
        AssertEquals("dim=Publish Date path=[] value=1 childCount=1\n  2010 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        // Author is drill-sideways + drill-down: Lisa
        // (drill-down) published once, and Bob
        // published once:
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    public virtual void TestMultipleRequestsPerDim()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("dim", true);

        Document doc = new Document();
        doc.Add(new FacetField("dim", "a", "x"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("dim", "a", "y"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("dim", "a", "z"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("dim", "b"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("dim", "c"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("dim", "d"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());

        // System.out.println("searcher=" + searcher);

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("dim", "a");
        DrillSidewaysResult r = GetNewDrillSideways(searcher, config, taxoReader).Search(null, ddq, 10);

        AssertEquals(3, r.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=6 childCount=4\n  a (3)\n  b (1)\n  c (1)\n  d (1)\n", r.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=dim path=[a] value=3 childCount=3\n  x (1)\n  y (1)\n  z (1)\n", r.Facets.GetTopChildren(10, "dim", "a").ToString());

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    private class Doc : IComparable<Doc>
    {
        internal string id;
        internal string contentToken;

        public Doc()
        {
        }

        // -1 if the doc is missing this dim, else the index
        // -into the values for this dim:
        internal int[] dims;

        // 2nd value per dim for the doc (so we test
        // multivalued fields):
        internal int[] dims2;
        internal bool deleted;

        public virtual int CompareTo(Doc other)
        {
            return id.CompareTo(other.id);
        }
    }

    private double aChance, bChance, cChance;

    private string RandomContentToken(bool isQuery)
    {
        double d = Random().NextDouble();
        if (isQuery)
        {
            if (d < 0.33)
            {
                return "a";
            }
            else if (d < 0.66)
            {
                return "b";
            }
            else
            {
                return "c";
            }
        }
        else
        {
            if (d <= aChance)
            {
                return "a";
            }
            else if (d < aChance + bChance)
            {
                return "b";
            }
            else
            {
                return "c";
            }
        }
    }

    public virtual void TestRandom()
    {
        while (aChance == 0.0)
        {
            aChance = Random().NextDouble();
        }
        while (bChance == 0.0)
        {
            bChance = Random().NextDouble();
        }
        while (cChance == 0.0)
        {
            cChance = Random().NextDouble();
        }
        // aChance = .01;
        // bChance = 0.5;
        // cChance = 1.0;
        double sum = aChance + bChance + cChance;
        aChance /= sum;
        bChance /= sum;
        cChance /= sum;

        int numDims = TestUtil.NextInt(Random(), 2, 5);
        // int numDims = 3;
        int numDocs = AtLeast(300);
        // int numDocs = 20;
        if (Verbose)
        {
            JavaSystem.Out.Println("numDims=" + numDims + " numDocs=" + numDocs + " aChance=" + JavaText.Format(aChance) + " bChance=" + JavaText.Format(bChance) + " cChance=" + JavaText.Format(cChance));
        }

        string[][] dimValues = new string[numDims][];
        int valueCount = 2;

        for (int dim = 0; dim < numDims; dim++)
        {
            HashSet<string> values = new HashSet<string>();
            while (values.Count < valueCount)
            {
                string val = TestUtil.RandomRealisticUnicodeString(Random());
                // String s = _TestUtil.randomString(random());
                if (val.Length > 0)
                {
                    values.Add(val);
                }
            }

            dimValues[dim] = values.ToArray();
            valueCount *= 2;
        }

        IList<Doc> docs = new List<Doc>();
        for (int i = 0; i < numDocs; i++)
        {
            Doc doc = new Doc();
            doc.id = "" + i;
            doc.contentToken = RandomContentToken(false);
            doc.dims = new int[numDims];
            doc.dims2 = new int[numDims];
            for (int dim = 0; dim < numDims; dim++)
            {
                if (Random().NextInt(5) == 3)
                {
                    // This doc is missing this dim:
                    doc.dims[dim] = -1;
                }
                else if (dimValues[dim].Length <= 4)
                {
                    int dimUpto = 0;
                    doc.dims[dim] = dimValues[dim].Length - 1;
                    while (dimUpto < dimValues[dim].Length)
                    {
                        if (Random().NextBoolean())
                        {
                            doc.dims[dim] = dimUpto;
                            break;
                        }

                        dimUpto++;
                    }
                }
                else
                {
                    doc.dims[dim] = Random().NextInt(dimValues[dim].Length);
                }

                if (Random().NextInt(5) == 3)
                {
                    // 2nd value:
                    doc.dims2[dim] = Random().NextInt(dimValues[dim].Length);
                }
                else
                {
                    doc.dims2[dim] = -1;
                }
            }

            docs.Add(doc);
        }

        Directory d = NewDirectory();
        Directory td = NewDirectory();

        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.InfoStream = InfoStream.NoOutput;
        RandomIndexWriter w = new RandomIndexWriter(Random(), d, iwc);
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(td, OpenMode.Create);
        FacetsConfig config = new FacetsConfig();
        for (int i = 0; i < numDims; i++)
        {
            config.SetMultiValued("dim" + i, true);
        }

        bool doUseDV = Random().NextBoolean();

        foreach (Doc rawDoc in docs)
        {
            Document doc = new Document();
            doc.Add(NewStringField("id", rawDoc.id, Field.Store.Yes));
            doc.Add(new SortedDocValuesField("id", new BytesRef(rawDoc.id)));
            doc.Add(NewStringField("content", rawDoc.contentToken, Field.Store.No));

            if (Verbose)
            {
                JavaSystem.Out.Println("  doc id=" + rawDoc.id + " token=" + rawDoc.contentToken);
            }

            for (int dim = 0; dim < numDims; dim++)
            {
                int dimValue = rawDoc.dims[dim];
                if (dimValue != -1)
                {
                    if (doUseDV)
                    {
                        doc.Add(new SortedSetDocValuesFacetField("dim" + dim, dimValues[dim][dimValue]));
                    }
                    else
                    {
                        doc.Add(new FacetField("dim" + dim, dimValues[dim][dimValue]));
                    }

                    doc.Add(new StringField("dim" + dim, dimValues[dim][dimValue], Field.Store.Yes));
                    doc.Add(new SortedSetDocValuesField("dim" + dim, new BytesRef(dimValues[dim][dimValue])));
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("    dim" + dim + "=" + new BytesRef(dimValues[dim][dimValue]));
                    }
                }

                int dimValue2 = rawDoc.dims2[dim];
                if (dimValue2 != -1)
                {
                    if (doUseDV)
                    {
                        doc.Add(new SortedSetDocValuesFacetField("dim" + dim, dimValues[dim][dimValue2]));
                    }
                    else
                    {
                        doc.Add(new FacetField("dim" + dim, dimValues[dim][dimValue2]));
                    }

                    doc.Add(new StringField("dim" + dim, dimValues[dim][dimValue2], Field.Store.Yes));
                    doc.Add(new SortedSetDocValuesField("dim" + dim, new BytesRef(dimValues[dim][dimValue2])));
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("      dim" + dim + "=" + new BytesRef(dimValues[dim][dimValue2]));
                    }
                }
            }

            w.AddDocument(config.Build(tw, doc));
        }

        if (Random().NextBoolean())
        {
            // Randomly delete a few docs:
            int numDel = TestUtil.NextInt(Random(), 1, (int)(numDocs * 0.05));
            if (Verbose)
            {
                JavaSystem.Out.Println("delete " + numDel);
            }

            int delCount = 0;
            while (delCount < numDel)
            {
                Doc doc = docs[Random().NextInt(docs.Count)];
                if (!doc.deleted)
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  delete id=" + doc.id);
                    }

                    doc.deleted = true;
                    w.DeleteDocuments(new Term("id", doc.id));
                    delCount++;
                }
            }
        }

        if (Random().NextBoolean())
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: forceMerge(1)...");
            }

            w.ForceMerge(1);
        }

        IndexReader r = w.GetReader();
        SortedSetDocValuesReaderState sortedSetDVState;
        IndexSearcher s = GetNewSearcher(r);

        if (doUseDV)
        {
            sortedSetDVState = new DefaultSortedSetDocValuesReaderState(s.IndexReader, config);
        }
        else
        {
            sortedSetDVState = null;
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("r.numDocs() = " + r.NumDocs);
        }

        // NRT open
        TaxonomyReader tr = new DirectoryTaxonomyReader(tw);

        int numIters = AtLeast(10);

        for (int iter = 0; iter < numIters; iter++)
        {
            string contentToken = Random().NextInt(30) == 17 ? null : RandomContentToken(true);
            int numDrillDown = TestUtil.NextInt(Random(), 1, Math.Min(4, numDims));
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter + " baseQuery=" + contentToken + " numDrillDown=" + numDrillDown + " useSortedSetDV=" + JavaText.Format(doUseDV));
            }

            string[][] drillDowns = new string[numDims][];

            int count = 0;
            while (count < numDrillDown)
            {
                int dim = Random().NextInt(numDims);
                if (drillDowns[dim] == null)
                {
                    if (Random().NextBoolean())
                    {
                        // Drill down on one value:
                        drillDowns[dim] = new string[] { dimValues[dim][Random().NextInt(dimValues[dim].Length)] };
                    }
                    else
                    {
                        int orCount = TestUtil.NextInt(Random(), 1, Math.Min(5, dimValues[dim].Length));
                        drillDowns[dim] = new string[orCount];
                        for (int i = 0; i < orCount; i++)
                        {
                            while (true)
                            {
                                string value = dimValues[dim][Random().NextInt(dimValues[dim].Length)];
                                for (int j = 0; j < i; j++)
                                {
                                    if (value.Equals(drillDowns[dim][j]))
                                    {
                                        value = null;
                                        break;
                                    }
                                }

                                if (value != null)
                                {
                                    drillDowns[dim][i] = value;
                                    break;
                                }
                            }
                        }
                    }

                    if (Verbose)
                    {
                        BytesRef[] values = new BytesRef[drillDowns[dim].Length];
                        for (int i = 0; i < values.Length; i++)
                        {
                            values[i] = new BytesRef(drillDowns[dim][i]);
                        }

                        JavaSystem.Out.Println("  dim" + dim + "=" + Arrays.ToString(values));
                    }

                    count++;
                }
            }

            Query baseQuery;
            if (contentToken == null)
            {
                baseQuery = MatchAllDocsQuery.Instance;
            }
            else
            {
                baseQuery = new TermQuery(new Term("content", contentToken));
            }

            DrillDownQuery ddq = new DrillDownQuery(config, baseQuery);

            for (int dim = 0; dim < numDims; dim++)
            {
                if (drillDowns[dim] != null)
                {
                    foreach (string value in drillDowns[dim])
                    {
                        // Sometimes use a "traditional" term query and sometimes use a two-phase approach to
                        // ensure code coverage:
                        if (Random().NextBoolean())
                        {
                            ddq.Add("dim" + dim, value);
                        }
                        else
                        {
                            ddq.Add("dim" + dim, SortedSetDocValuesField.NewSlowExactQuery("dim" + dim, new BytesRef(value)));
                        }
                    }
                }
            }

            Query filter;
            if (Random().NextInt(7) == 6)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  only-even filter");
                }

                filter = new AnonymousQuery();
            }
            else
            {
                filter = null;
            }

            // Verify docs are always collected in order.  If we
            // had an AssertingScorer it could catch it when
            // Weight.scoresDocsOutOfOrder lies!:
            GetNewDrillSideways(s, config, tr).Search(ddq, new SimpleCollectorManager(numDocs, Comparer<CollectedResult>.Create((a, b) => a.DocAndScore.doc.CompareTo(b.DocAndScore.doc)), ScoreMode.CompleteNoScores));

            Sort sort = new Sort(new SortField("id", SortFieldType.String));
            DrillSideways ds;
            if (doUseDV)
            {
                ds = GetNewDrillSideways(s, config, sortedSetDVState);
            }
            else
            {
                ds = GetNewDrillSidewaysBuildFacetsResult(s, config, tr);
            }

            DSResults actual = new DSResults();
            if (Random().NextBoolean())
            {
                DrillSidewaysResult dsr = ds.Search(ddq, filter, null, numDocs, sort, true);
                actual.resultCount = dsr.Hits.TotalHits;
                foreach (ScoreDoc scoreDoc in dsr.Hits.ScoreDocs)
                {
                    actual.results.Add(new DocAndScore(scoreDoc.Doc, scoreDoc.Score));
                }

                actual.facets = dsr.Facets;
            }
            else
            {
                // can't support filter queries with this impl
                filter = null;

                ICollectorManager<SimpleCollector, IList<DocAndScore>> manager = new SimpleCollectorManager(numDocs, Comparer<CollectedResult>.Create((a, b) => string.CompareOrdinal(a.Id, b.Id)));
                // Because we validate the scores computed through DrillSideways against those found through
                // a direct search
                // against IndexSearcher, make sure our Collectors announce themselves as requiring scores.
                // See conversation
                // in LUCENE-10060 where this bug was introduced and then discovered:
                AssertTrue(manager.NewCollector().scoreMode.NeedsScores);
                DrillSideways.ConcurrentDrillSidewaysResult<IList<DocAndScore>> cr = ds.Search(ddq, manager);
                actual.results = cr.CollectorResult;
                actual.resultCount = new TotalHits(actual.results.Count, TotalHitsRelation.EqualTo);
                actual.facets = cr.Facets;
            }

            TestFacetResult expected = SlowDrillSidewaysSearch(s, docs, contentToken, drillDowns, dimValues, filter);

            TopDocs hits = s.Search(baseQuery, numDocs);
            Dictionary<string, float> scores = new Dictionary<string, float>();
            foreach (ScoreDoc sd in hits.ScoreDocs)
            {
                scores.Put(s.GetStoredFields().GetDocument(sd.Doc).Get("id"), sd.Score);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  verify all facets");
            }

            VerifyEquals(dimValues, s, expected, actual, scores, doUseDV);

            // Make sure drill down doesn't change score:
            Query q = ddq;
            if (filter != null)
            {
                q = new BooleanQuery.Builder().Add(q, Occur.Must).Add(filter, Occur.Filter).Build();
            }

            TopDocs ddqHits = s.Search(q, numDocs);
            AssertEquals(expected.hits.Count, ddqHits.TotalHits.Value);
            for (int i = 0; i < expected.hits.Count; i++)
            {
                // Score should be IDENTICAL:
                AssertEquals(scores[expected.hits[i].id], ddqHits.ScoreDocs[i].Score, 0.0F);
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, tr, tw, d, td);
    }

    private sealed class AnonymousQuery() : Query
    {
        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, scoreMode, boost);
        }

        private sealed class AnonymousConstantScoreWeight(Query pclass, ScoreMode scoreMode, float boost) : ConstantScoreWeight(pclass, boost)
        {
            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                DocIdSetIterator approximation = DocIdSetIterator.All(context.Reader.MaxDoc);
                var scorer = new ConstantScoreScorer(Score(), scoreMode, new AnonymousTwoPhaseIterator(approximation, context));
                return new DefaultScorerSupplier(scorer);
            }

            private sealed class AnonymousTwoPhaseIterator(DocIdSetIterator approximation, LeafReaderContext context) : TwoPhaseIterator(approximation)
            {
                public override bool Matches()
                {
                    int docID = approximation.DocID;
                    return (int.Parse(context.Reader.GetStoredFields().GetDocument(docID).Get("id"), CultureInfo.InvariantCulture) & 1) == 0;
                }

                public override float MatchCost => 1000F;
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "drillSidewaysTestFilter";
        }

        public override bool Equals(Query o)
        {
            return o == this;
        }

        public override int GetHashCode()
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        }
    }

    public virtual void TestFinishOnAllDimsNoHitsQuery()
    {
        using (Directory dir = NewDirectory())
        using (Directory taxoDir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        using (DirectoryTaxonomyWriter taxoW = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create))
        {
            FacetsConfig facetsConfig = new FacetsConfig();

            Document d = new Document();
            d.Add(new FacetField("foo", "bar"));
            w.AddDocument(facetsConfig.Build(taxoW, d));

            using (IndexReader r = w.GetReader())
            using (TaxonomyReader taxoR = new DirectoryTaxonomyReader(taxoW))
            {
                IndexSearcher searcher = new DrillSidewaysAssertingIndexSearcher(r);

                // Creating a query that matches nothing to make sure #finish still gets called on all
                // facet collectors:
                Query baseQuery = MatchNoDocsQuery.Instance;
                DrillDownQuery ddq = new DrillDownQuery(facetsConfig, baseQuery);
                ddq.Add("foo", "bar");
                DrillSideways drillSideways = new AnonymousDrillSideways3(searcher, facetsConfig, taxoR);

                SimpleCollectorManager cm = new SimpleCollectorManager(10, Comparer<CollectedResult>.Create((a, b) => a.DocAndScore.doc.CompareTo(b.DocAndScore.doc)));
                DrillSideways.ConcurrentDrillSidewaysResult<IList<DocAndScore>> result = drillSideways.Search(ddq, cm);
                AssertEquals(0, result.CollectorResult.Count);

                // Make sure the "matching docs" are still populated with the appropriate leaf reader
                // context, which happens as part of #finish getting called:
                AssertEquals(1, result.DrillDownFacetsCollector.GetMatchingDocs().Count);
                AssertEquals(1, result.DrillDownFacetsCollector.GetMatchingDocs()[0].Context.Reader.MaxDoc);
                AssertEquals(1, result.DrillSidewaysFacetsCollector.Length);
                AssertEquals(1, result.DrillSidewaysFacetsCollector[0].GetMatchingDocs().Count);
                AssertEquals(1, result.DrillSidewaysFacetsCollector[0].GetMatchingDocs()[0].Context.Reader.MaxDoc);
            }
        }
    }

    private sealed class AnonymousDrillSideways3(IndexSearcher searcher, FacetsConfig facetsConfig, TaxonomyReader taxoR) : DrillSideways(searcher, facetsConfig, taxoR)
    {
        protected override FacetsCollectorManager CreateDrillDownFacetsCollectorManager()
        {
            return new AssertingFacetsCollectorManager();
        }

        protected override FacetsCollectorManager CreateDrillSidewaysFacetsCollectorManager()
        {
            return new AssertingFacetsCollectorManager();
        }
    }

    private class Counters
    {
        internal int[][] counts;

        public Counters(string[][] dimValues)
        {
            counts = new int[dimValues.Length][];
            for (int dim = 0; dim < dimValues.Length; dim++)
            {
                counts[dim] = new int[dimValues[dim].Length];
            }
        }

        public virtual void Inc(int[] dims, int[] dims2)
        {
            Inc(dims, dims2, -1);
        }

        public virtual void Inc(int[] dims, int[] dims2, int onlyDim)
        {
            if (Asserts.Enabled && !(dims.Length == counts.Length))
                throw new InvalidOperationException("dims.Length==counts.Length");
            if (Asserts.Enabled && !(dims2.Length == counts.Length))
                throw new InvalidOperationException("dims2.Length==counts.Length");
            for (int dim = 0; dim < dims.Length; dim++)
            {
                if (onlyDim == -1 || dim == onlyDim)
                {
                    if (dims[dim] != -1)
                    {
                        counts[dim][dims[dim]]++;
                    }

                    if (dims2[dim] != -1 && dims2[dim] != dims[dim])
                    {
                        counts[dim][dims2[dim]]++;
                    }
                }
            }
        }
    }

    private class TestFacetResult
    {
        internal IList<Doc> hits;
        internal int[][] counts;
        internal int[] uniqueCounts;

        public TestFacetResult()
        {
        }
    }

    private class DocAndScore
    {
        internal readonly int doc;
        internal readonly float score;

        internal DocAndScore(int doc, float score)
        {
            this.doc = doc;
            this.score = score;
        }

        internal DocAndScore(DocAndScore other)
        {
            this.doc = other.doc;
            this.score = other.score;
        }
    }

    private class DSResults
    {
        internal TotalHits resultCount;
        internal IList<DocAndScore> results = new List<DocAndScore>();
        internal Facets facets;
    }

    private record CollectedResult(DocAndScore DocAndScore, string Id)
    {
    }

    private abstract class SimpleLeafCollector : ILeafCollector
    {
        protected Scorable scorer;
        public abstract void SetScorer(Scorable scorer);
        public abstract void Collect(int doc);
    }

    private class SimpleCollector : ICollector
    {
        internal readonly ScoreMode scoreMode;
        internal readonly IList<CollectedResult> hits = new List<CollectedResult>();

        internal SimpleCollector(ScoreMode scoreMode)
        {
            this.scoreMode = scoreMode;
        }

        public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            int docBase = context.DocBase;
            SortedDocValues idVals = DocValues.GetSorted(context.Reader, "id");

            return new AnonymousSimpleLeafCollector(this, idVals, docBase);
        }

        private sealed class AnonymousSimpleLeafCollector(SimpleCollector pclass, SortedDocValues idVals, int docBase) : SimpleLeafCollector
        {
            public override void SetScorer(Scorable scorer)
            {
                base.scorer = scorer;
            }

            public override void Collect(int doc)
            {
                float score = scorer.Score();
                string id = null;
                if (idVals.AdvanceExact(doc))
                {
                    id = idVals.LookupOrd(idVals.OrdValue).Utf8ToString();
                }

                pclass.hits.Add(new CollectedResult(new DocAndScore(docBase + doc, score), id));
            }
        }

        public virtual ScoreMode ScoreMode => scoreMode;
    }

    private class SimpleCollectorManager : ICollectorManager<SimpleCollector, IList<DocAndScore>>
    {
        private readonly int numDocs;
        private readonly IComparer<CollectedResult> comparator;
        private readonly ScoreMode scoreMode;

        internal SimpleCollectorManager(int numDocs, IComparer<CollectedResult> comparator) : this(numDocs, comparator, ScoreMode.Complete)
        {
        }

        internal SimpleCollectorManager(int numDocs, IComparer<CollectedResult> comparator, ScoreMode scoreMode)
        {
            this.numDocs = numDocs;
            this.comparator = comparator;
            this.scoreMode = scoreMode;
        }

        public virtual SimpleCollector NewCollector()
        {
            return new SimpleCollector(scoreMode);
        }

        public virtual IList<DocAndScore> Reduce(ICollection<SimpleCollector> collectors)
        {
            IList<CollectedResult> all = new List<CollectedResult>();
            foreach (SimpleCollector c in collectors)
            {
                all.AddAll(c.hits);
            }

            // Just sorts using the provided comparator returns up to 'numDocs'.
            // This is an inefficient way to go about doing this, but it's only for unit testing.
            return all.Stream().Sorted(comparator).Map(cr => new DocAndScore(cr.DocAndScore)).Limit(numDocs).ToList();
        }
    }

    // We can't use AssertingIndexSearcher unfortunately since it may randomly decide to bulk
    // score a sub-range of docs instead of all docs at once. This is incompatible will drill
    // sideways, so we have to do our own check here. This just makes sure we call #finish on
    // the last leaf. It's too bad we need to do this and maybe some day we can clean this up
    // by rethinking drill-sideways:
    private sealed class DrillSidewaysAssertingIndexSearcher : IndexSearcher
    {
        internal DrillSidewaysAssertingIndexSearcher(IndexReader r) : base(r)
        {
        }

        protected override void Search(LeafReaderContextPartition[] partitions, Weight weight, ICollector collector)
        {
            AssertingCollector assertingCollector = AssertingCollector.Wrap(collector);
            base.Search(partitions, weight, assertingCollector);
            if (Asserts.Enabled && !assertingCollector.hasFinishedCollectingPreviousLeaf)
                throw new InvalidOperationException("assertingCollector.hasFinishedCollectingPreviousLeaf");
        }
    }

    private sealed class AssertingFacetsCollectorManager : FacetsCollectorManager
    {
        public override FacetsCollector NewCollector()
        {
            return new AssertingFacetsCollector();
        }

        public override FacetsCollector Reduce(ICollection<FacetsCollector> collectors)
        {
            foreach (FacetsCollector fc in collectors)
            {
                if (Asserts.Enabled && !(fc is AssertingFacetsCollector))
                    throw new InvalidOperationException("fcisAssertingFacetsCollector");
                if (Asserts.Enabled && !(((AssertingFacetsCollector)fc).hasFinishedLastLeaf == true))
                    throw new InvalidOperationException("((AssertingFacetsCollector)fc).hasFinishedLastLeaf==true");
            }

            return base.Reduce(collectors);
        }
    }

    private sealed class AssertingFacetsCollector : FacetsCollector
    {
        internal bool hasFinishedLastLeaf = true;

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            if (Asserts.Enabled && !hasFinishedLastLeaf)
                throw new InvalidOperationException("hasFinishedLastLeaf");
            hasFinishedLastLeaf = false;
            base.DoSetNextReader(context);
        }

        public override void Finish()
        {
            hasFinishedLastLeaf = true;
            base.Finish();
        }
    }

    private int[] GetTopNOrds(int[] counts, string[] values, int topN)
    {
        int[] ids = new int[counts.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = i;
        }

        // Naive (on purpose, to reduce bug in tester/gold):
        // sort all ids, then return top N slice:
        new AnonymousInPlaceMergeSorter(ids, counts, values).Sort(0, ids.Length);

        if (topN > ids.Length)
        {
            topN = ids.Length;
        }

        int numSet = topN;
        for (int i = 0; i < topN; i++)
        {
            if (counts[ids[i]] == 0)
            {
                numSet = i;
                break;
            }
        }

        int[] topNIDs = new int[numSet];
        Array.Copy(ids, 0, topNIDs, 0, topNIDs.Length);
        return topNIDs;
    }

    private sealed class AnonymousInPlaceMergeSorter(int[] ids, int[] counts, string[] values) : InPlaceMergeSorter
    {
        protected override void Swap(int i, int j)
        {
            int id = ids[i];
            ids[i] = ids[j];
            ids[j] = id;
        }

        protected override int Compare(int i, int j)
        {
            int counti = counts[ids[i]];
            int countj = counts[ids[j]];
            // Sort by count descending...
            if (counti > countj)
            {
                return -1;
            }
            else if (counti < countj)
            {
                return 1;
            }
            else
            {
                // ... then by label ascending:
                return new BytesRef(values[ids[i]]).CompareTo(new BytesRef(values[ids[j]]));
            }
        }
    }

    private TestFacetResult SlowDrillSidewaysSearch(IndexSearcher s, IList<Doc> docs, string contentToken, string[][] drillDowns, string[][] dimValues, Query onlyEven)
    {
        int numDims = dimValues.Length;

        IList<Doc> hits = new List<Doc>();
        Counters drillDownCounts = new Counters(dimValues);
        Counters[] drillSidewaysCounts = new Counters[dimValues.Length];
        for (int dim = 0; dim < numDims; dim++)
        {
            drillSidewaysCounts[dim] = new Counters(dimValues);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("  compute expected");
        }

    nextDoc:
        foreach (Doc doc in docs)
        {
            if (doc.deleted)
            {
                continue;
            }

            if (onlyEven != null & (int.Parse(doc.id, CultureInfo.InvariantCulture) & 1) != 0)
            {
                continue;
            }

            if (contentToken == null || doc.contentToken.Equals(contentToken))
            {
                int failDim = -1;
                for (int dim = 0; dim < numDims; dim++)
                {
                    if (drillDowns[dim] != null)
                    {
                        string docValue = doc.dims[dim] == -1 ? null : dimValues[dim][doc.dims[dim]];
                        string docValue2 = doc.dims2[dim] == -1 ? null : dimValues[dim][doc.dims2[dim]];
                        bool matches = false;
                        foreach (string value in drillDowns[dim])
                        {
                            if (value.Equals(docValue) || value.Equals(docValue2))
                            {
                                matches = true;
                                break;
                            }
                        }

                        if (!matches)
                        {
                            if (failDim == -1)
                            {
                                // Doc could be a near-miss, if no other dim fails
                                failDim = dim;
                            }
                            else
                            {
                                // Doc isn't a hit nor a near-miss
                                continue nextDoc;
                            }
                        }
                    }
                }

                if (failDim == -1)
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("    exp: id=" + doc.id + " is a hit");
                    }
                    // Hit:
                    hits.Add(doc);
                    drillDownCounts.Inc(doc.dims, doc.dims2);
                    for (int dim = 0; dim < dimValues.Length; dim++)
                    {
                        drillSidewaysCounts[dim].Inc(doc.dims, doc.dims2);
                    }
                }
                else
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("    exp: id=" + doc.id + " is a near-miss on dim=" + failDim);
                    }

                    drillSidewaysCounts[failDim].Inc(doc.dims, doc.dims2, failDim);
                }
            }
        }

        Dictionary<string, int> idToDocID = new Dictionary<string, int>();
        for (int i = 0; i < s.IndexReader.MaxDoc; i++)
        {
            idToDocID.Put(s.GetStoredFields().GetDocument(i).Get("id"), i);
        }

        Collections.Sort(hits);

        TestFacetResult res = new TestFacetResult();
        res.hits = hits;
        res.counts = new int[numDims][];
        res.uniqueCounts = new int[numDims];
        for (int dim = 0; dim < numDims; dim++)
        {
            if (drillDowns[dim] != null)
            {
                res.counts[dim] = drillSidewaysCounts[dim].counts[dim];
            }
            else
            {
                res.counts[dim] = drillDownCounts.counts[dim];
            }

            int uniqueCount = 0;
            for (int j = 0; j < res.counts[dim].Length; j++)
            {
                if (res.counts[dim][j] != 0)
                {
                    uniqueCount++;
                }
            }

            res.uniqueCounts[dim] = uniqueCount;
        }

        return res;
    }

    private void VerifyEquals(string[][] dimValues, IndexSearcher s, TestFacetResult expected, DSResults actual, Dictionary<string, float> scores, bool isSortedSetDV)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("  verify totHits=" + expected.hits.Count);
        }

        AssertEquals(expected.hits.Count, actual.resultCount.Value);
        AssertEquals(expected.hits.Count, actual.results.Count);
        for (int i = 0; i < expected.hits.Count; i++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("    hit " + i + " expected=" + expected.hits[i].id);
            }

            AssertEquals(expected.hits[i].id, s.GetStoredFields().GetDocument(actual.results[i].doc).Get("id"));
            // Score should be IDENTICAL:
            AssertEquals(scores[expected.hits[i].id], actual.results[i].score, 0.0F);
        }

        for (int dim = 0; dim < expected.counts.Length; dim++)
        {
            int topN = Random().NextBoolean() ? dimValues[dim].Length : TestUtil.NextInt(Random(), 1, dimValues[dim].Length);
            FacetResult fr = actual.facets.GetTopChildren(topN, "dim" + dim);
            if (Verbose)
            {
                JavaSystem.Out.Println("    dim" + dim + " topN=" + topN + " (vs " + dimValues[dim].Length + " unique values)");
                JavaSystem.Out.Println("      actual");
            }

            int idx = 0;
            Dictionary<string, int> actualValues = new Dictionary<string, int>();

            if (fr != null)
            {
                foreach (LabelAndValue labelValue in fr.LabelValues)
                {
                    actualValues.Put(labelValue.Label, labelValue.Value.IntValue);
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("        " + idx + ": " + new BytesRef(labelValue.Label) + ": " + labelValue.Value);
                        idx++;
                    }
                }

                AssertEquals("dim=" + dim, expected.uniqueCounts[dim], fr.ChildCount);
            }

            if (topN < dimValues[dim].Length)
            {
                int[] topNIDs = GetTopNOrds(expected.counts[dim], dimValues[dim], topN);
                if (Verbose)
                {
                    idx = 0;
                    JavaSystem.Out.Println("      expected (sorted)");
                    foreach (int expectedOrd in topNIDs)
                    {
                        string value = dimValues[dim][expectedOrd];
                        JavaSystem.Out.Println("        " + idx + ": " + new BytesRef(value) + ": " + expected.counts[dim][expectedOrd]);
                        idx++;
                    }
                }

                if (Verbose)
                {
                    JavaSystem.Out.Println("      topN=" + topN + " expectedTopN=" + topNIDs.Length);
                }

                if (fr != null)
                {
                    AssertEquals(topNIDs.Length, fr.LabelValues.Length);
                }
                else
                {
                    AssertEquals(0, topNIDs.Length);
                }

                for (int i = 0; i < topNIDs.Length; i++)
                {
                    int expectedOrd = topNIDs[i];
                    AssertEquals(expected.counts[dim][expectedOrd], fr.LabelValues[i].Value.IntValue);
                    if (isSortedSetDV)
                    {
                        // Tie-break facet labels are only in unicode
                        // order with SortedSetDVFacets:
                        AssertEquals("value @ idx=" + i, dimValues[dim][expectedOrd], fr.LabelValues[i].Label);
                    }
                }
            }
            else
            {
                if (Verbose)
                {
                    idx = 0;
                    JavaSystem.Out.Println("      expected (unsorted)");
                    for (int i = 0; i < dimValues[dim].Length; i++)
                    {
                        string value = dimValues[dim][i];
                        if (expected.counts[dim][i] != 0)
                        {
                            JavaSystem.Out.Println("        " + idx + ": " + new BytesRef(value) + ": " + expected.counts[dim][i]);
                            idx++;
                        }
                    }
                }

                int setCount = 0;
                for (int i = 0; i < dimValues[dim].Length; i++)
                {
                    string value = dimValues[dim][i];
                    if (expected.counts[dim][i] != 0)
                    {
                        AssertTrue(actualValues.ContainsKey(value));
                        AssertEquals(expected.counts[dim][i], actualValues[value]);
                        setCount++;
                    }
                    else
                    {
                        AssertFalse(actualValues.ContainsKey(value));
                    }
                }

                AssertEquals(setCount, actualValues.Count);
            }
        }
    }

    public virtual void TestEmptyIndex()
    {
        // LUCENE-5045: make sure DrillSideways works with an empty index
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        // Count "Author"
        FacetsConfig config = new FacetsConfig();
        DrillSideways ds = GetNewDrillSideways(searcher, config, taxoReader);
        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");

        DrillSidewaysResult r = ds.Search(ddq, 10); // this used to fail on IllegalArgEx
        AssertEquals(0, r.Hits.TotalHits.Value);

        r = ds.Search(ddq, null, null, 10, new Sort(new SortField("foo", SortFieldType.Int)), false); // this used to fail on IllegalArgEx
        AssertEquals(0, r.Hits.TotalHits.Value);

        writer.Dispose();
        IOUtils.Dispose(taxoWriter, searcher.IndexReader, taxoReader, dir, taxoDir);
    }

    public virtual void TestNoDrillDownFacetCollection()
    {
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("Publish Date", true);

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "15"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2010", "10", "20"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Lisa"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "1"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Susan"));
        doc.Add(new FacetField("Publish Date", "2012", "1", "7"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        doc = new Document();
        doc.Add(new FacetField("Author", "Frank"));
        doc.Add(new FacetField("Publish Date", "1999", "5", "5"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        // Sometimes pass an ExecutorService to test both paths for providing null drill down collectors
        // The actual configuration of the ExecutorService doesn't matter at all:
        TaskScheduler executorService = null;
        if (Random().NextBoolean())
        {
            executorService = TestTaskSchedulers.CreateLimited(1);
        }

        // Don't collect for drill down faceting
        DrillSideways ds = new AnonymousDrillSideways4(searcher, config, taxoReader, executorService);

        // Another simple case: drill-down on single fields
        // but OR of two values
        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Author", "Bob");
        DrillSidewaysResult r = ds.Search(null, ddq, 10);
        Facets facets = r.Facets;
        AssertEquals(3, r.Hits.TotalHits.Value);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", facets.GetTopChildren(10, "Author").ToString());
        // Because we don't collect drill-downs, we shouldn't be able to get counts for Publish Date
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(10, "Publish Date"));

        AssertTrue(facets is MultiFacets);
        IList<FacetResult> allResults = facets.GetAllDims(10);
        // Should only have the one dimension because we didn't collect for drill down
        AssertEquals(1, allResults.Count);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n  Susan (1)\n  Frank (1)\n", allResults[0].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> topNDimsResult = facets.GetTopDims(1, 2);
        AssertEquals(1, topNDimsResult.Count);
        AssertEquals("dim=Author path=[] value=5 childCount=4\n  Lisa (2)\n  Bob (1)\n", topNDimsResult[0].ToString());

        // test getAllDims(0)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));
        // More interesting case: drill-down on two fields
        ddq = new DrillDownQuery(config);
        ddq.Add("Author", "Lisa");
        ddq.Add("Publish Date", "2010");
        r = ds.Search(null, ddq, 10);
        AssertEquals(1, r.Hits.TotalHits.Value);
        // Should be able to count on both fields since they're both drill sideways cases
        AssertEquals("dim=Publish Date path=[] value=2 childCount=2\n  2010 (1)\n  2012 (1)\n", r.Facets.GetTopChildren(10, "Publish Date").ToString());
        AssertEquals("dim=Author path=[] value=2 childCount=2\n  Bob (1)\n  Lisa (1)\n", r.Facets.GetTopChildren(10, "Author").ToString());

        // TaskScheduler requires no shutdown

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    private sealed class AnonymousDrillSideways4(IndexSearcher searcher, FacetsConfig config, TaxonomyReader taxoReader, TaskScheduler executorService) : DrillSideways(searcher, config, taxoReader, null, executorService)
    {
        protected override FacetsCollectorManager CreateDrillDownFacetsCollectorManager()
        {
            return null;
        }
    }

    public virtual void TestScorer()
    {
        // LUCENE-6001 some scorers, e.g. ReqExlScorer, can hit NPE if cost is called after nextDoc
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        // Writes facet ords to a separate directory from the
        // main index:
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(NewTextField("field", "foo bar", Field.Store.No));
        doc.Add(new FacetField("Author", "Bob"));
        doc.Add(new FacetField("dim", "a"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        // NRT open
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());

        // NRT open
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        DrillSideways ds = GetNewDrillSideways(searcher, config, taxoReader);

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "foo")), Occur.Must);
        bq.Add(new TermQuery(new Term("field", "bar")), Occur.MustNot);
        DrillDownQuery ddq = new DrillDownQuery(config, bq.Build());
        ddq.Add("field", "foo");
        ddq.Add("author", bq.Build());
        ddq.Add("dim", bq.Build());
        DrillSidewaysResult r = ds.Search(null, ddq, 10);
        AssertEquals(0, r.Hits.TotalHits.Value);

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    public virtual void TestExtendedDrillSidewaysResult()
    {
        // LUCENE-9945: Extend DrillSideways to support exposing FacetCollectors directly
        Directory dir = NewDirectory();
        Directory taxoDir = NewDirectory();

        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("dim", true);

        Document doc = new Document();
        doc.Add(new FacetField("dim", "a"));
        writer.AddDocument(config.Build(taxoWriter, doc));

        Document doc2 = new Document();
        doc.Add(new FacetField("dim", "x"));
        writer.AddDocument(config.Build(taxoWriter, doc2));

        // open NRT
        IndexSearcher searcher = GetNewSearcher(writer.GetReader());
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoWriter);

        DrillDownQuery ddq = new DrillDownQuery(config);
        ddq.Add("dim", "x");

        DrillSideways ds = GetNewDrillSidewaysBuildFacetsResult(searcher, config, taxoReader);

        SimpleCollectorManager manager = new SimpleCollectorManager(10, Comparer<CollectedResult>.Create((a, b) => FloatUtils.Compare(b.DocAndScore.score, a.DocAndScore.score)));

        DrillSidewaysResult r = ds.Search(ddq, manager);

        // compute Facets using exposed FacetCollectors from DrillSidewaysResult
        Dictionary<string, Facets> drillSidewaysFacets = new Dictionary<string, Facets>();
        Facets drillDownFacets = GetTaxonomyFacetCounts(taxoReader, config, r.DrillDownFacetsCollector);
        if (r.DrillSidewaysFacetsCollector != null)
        {
            for (int i = 0; i < r.DrillSidewaysFacetsCollector.Length; i++)
            {
                drillSidewaysFacets.Put(r.DrillSidewaysDims[i], GetTaxonomyFacetCounts(taxoReader, config, r.DrillSidewaysFacetsCollector[i]));
            }
        }

        Facets facets;
        if (drillSidewaysFacets.IsEmpty())
        {
            facets = drillDownFacets;
        }
        else
        {
            facets = new MultiFacets(drillSidewaysFacets, drillDownFacets);
        }

        // Facets computed using FacetsCollector exposed in DrillSidewaysResult
        // should match the Facets computed by {@link DrillSideways#buildFacetsResult}
        FacetResult facetResultActual = facets.GetTopChildren(2, "dim");
        FacetResult facetResultExpected = r.Facets.GetTopChildren(2, "dim");

        AssertEquals(facetResultExpected.Dim, facetResultActual.Dim);
        AssertEquals(facetResultExpected.Path.Length, facetResultActual.Path.Length);
        AssertEquals(facetResultExpected.Value, facetResultActual.Value);
        AssertEquals(facetResultExpected.ChildCount, facetResultActual.ChildCount);

        writer.Dispose();
        IOUtils.Dispose(searcher.IndexReader, taxoReader, taxoWriter, dir, taxoDir);
    }

    public virtual void TestDrillSidewaysSearchUseCorrectIterator()
    {
        // This test reproduces an issue (see GitHub #12211) where DrillSidewaysScorer would ultimately
        // cause multiple consecutive calls to TwoPhaseIterator::matches, which results in a failed
        // assert in the PostingsReaderBase implementation (or a failing to match a document that should
        // have matched, if asserts are disabled).
        Directory dir = NewDirectory();
        var iwc = new IndexWriterConfig(new StandardAnalyzer());
        var indexWriter = new IndexWriter(dir, iwc);
        var taxoDir = NewDirectory();
        var taxonomyWriter = new DirectoryTaxonomyWriter(taxoDir);
        var facetsConfig = new FacetsConfig();
        facetsConfig.SetRequireDimCount("dim1", true);
        facetsConfig.SetDrillDownTermsIndexing("dim1", FacetsConfig.DrillDownTermsIndexing.All);
        // Add a doc that we'll try to match
        var doc = new Document();
        doc.Add(new TextField("content", "bt tv v1 1b b1 10 04 40 08 81 14 48", Field.Store.No));
        doc.Add(new FacetField("dim1", "dim1"));
        indexWriter.AddDocument(facetsConfig.Build(taxonomyWriter, doc));
        // Add some more docs as filler in the index
        for (int i = 0; i < 25; i++)
        {
            var fillerDoc = new Document();
            fillerDoc.Add(new TextField("content", "content", Field.Store.No));
            fillerDoc.Add(new FacetField("dim1", "dim1"));
            indexWriter.AddDocument(facetsConfig.Build(taxonomyWriter, fillerDoc));
        }

        taxonomyWriter.Commit();
        indexWriter.Commit();
        var taxonomyReader = new DirectoryTaxonomyReader(taxoDir);
        var indexReader = DirectoryReader.Open(indexWriter);
        var searcher = new IndexSearcher(indexReader);
        var drill = new DrillSideways(searcher, facetsConfig, taxonomyReader);
        var drillDownQuery = new DrillDownQuery(facetsConfig, new PhraseQuery("content", "bt", "tv", "v1", "1b", "b1", "10", "04", "40", "08", "81", "14", "48"));
        drillDownQuery.Add("dim1", "dim1");
        var result = drill.Search(drillDownQuery, 99);
        // We expect to match exactly one document from the query above
        AssertEquals(1, result.Hits.TotalHits.Value);

        indexReader.Dispose();
        taxonomyReader.Dispose();
        taxonomyWriter.Dispose();
        indexWriter.Dispose();
        dir.Dispose();
        taxoDir.Dispose();
    }
}
