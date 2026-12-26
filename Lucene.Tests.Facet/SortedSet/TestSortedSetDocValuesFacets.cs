using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet.SortedSet;

public class TestSortedSetDocValuesFacets : FacetTestCase
{
    // NOTE: TestDrillSideways.testRandom also sometimes
    // randomly uses SortedSetDV
    public virtual void TestBasic()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("a", true);
        config.SetMultiValued("b", true);
        config.SetRequireDimCount("b", true);
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("a", "bar"));
            doc.Add(new SortedSetDocValuesFacetField("a", "zoo"));
            doc.Add(new SortedSetDocValuesFacetField("b", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("b", "buzz"));
            writer.AddDocument(config.Build(doc));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("b", "buzz"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    // value for dim a should be -1 since it's multivalued but doesn't require dim counts:
                    AssertEquals("dim=a path=[] value=-1 childCount=3\n  foo (2)\n  bar (1)\n  zoo (1)\n", facets.GetTopChildren(10, "a").ToString());
                    // value for dim b should be 2 since it's multivalued but _does_ require dim counts:
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  buzz (2)\n  baz (1)\n", facets.GetTopChildren(10, "b").ToString());

                    // test getAllChildren
                    AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 3, -1, new LabelAndValue("bar", 1), new LabelAndValue("foo", 2), new LabelAndValue("zoo", 1));

                    // test getAllDims
                    IList<FacetResult> results = facets.GetAllDims(10);
                    AssertEquals(2, results.Count);
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  buzz (2)\n  baz (1)\n", results[0].ToString());
                    AssertEquals("dim=a path=[] value=-1 childCount=3\n  foo (2)\n  bar (1)\n  zoo (1)\n", results[1].ToString());

                    // test getTopDims(10, 10) and expect same results from getAllDims(10)
                    IList<FacetResult> allDimsResults = facets.GetTopDims(10, 10);
                    AssertEquals(results, allDimsResults);

                    // test getTopDims(2, 1)
                    IList<FacetResult> topDimsResults = facets.GetTopDims(2, 1);
                    AssertEquals(2, topDimsResults.Count);
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  buzz (2)\n", topDimsResults[0].ToString());
                    AssertEquals("dim=a path=[] value=-1 childCount=3\n  foo (2)\n", topDimsResults[1].ToString());

                    // test getAllDims
                    IList<FacetResult> results2 = facets.GetAllDims(1);
                    AssertEquals(2, results2.Count);
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  buzz (2)\n", results2[0].ToString());

                    // test getTopDims(1, 1)
                    IList<FacetResult> topDimsResults1 = facets.GetTopDims(1, 1);
                    AssertEquals(1, topDimsResults1.Count);
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  buzz (2)\n", topDimsResults1[0].ToString());

                    // test getTopDims(0)
                    ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

                    // test getSpecificValue
                    AssertEquals(2, facets.GetSpecificValue("a", "foo"));
                    ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("a", "foo", "bar"));

                    // DrillDown:
                    DrillDownQuery q = new DrillDownQuery(config);
                    q.Add("a", "foo");
                    q.Add("b", "baz");
                    TopDocs hits = searcher.Search(q, 1);
                    AssertEquals(1, hits.TotalHits.Value);
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    // test tricky combinations of the three config: MultiValued, Hierarchical, and RequireDimCount of
    // a dim
    public virtual void TestCombinationsOfConfig()
    {
        FacetsConfig config = new FacetsConfig();

        // case 1: dimension "a" is hierarchical and non-multiValued
        // expect returns counts[pathOrd]
        config.SetMultiValued("a", false);
        config.SetHierarchical("a", true);

        // case 2:  dimension "b" is hierarchical and multiValued and setRequireDimCount = true
        // expect returns counts[pathOrd]
        config.SetMultiValued("b", true);
        config.SetHierarchical("b", true);
        config.SetRequireDimCount("b", true);

        // case 3: dimension "c" is hierarchical and multiValued and setRequireDimCount != true
        // expect always returns counts[pathOrd] for Hierarchical = true
        config.SetMultiValued("c", true);
        config.SetHierarchical("c", true);

        // case 4: dimension "d" is non-hierarchical but multiValued and setRequireDimCount = true
        // expect returns counts[pathOrd]
        config.SetMultiValued("d", true);
        config.SetHierarchical("d", false);
        config.SetRequireDimCount("d", true);

        // case 4: dimension "e" that is non-hierarchical and multiValued and setRequireDimCount = false
        // expect returns -1, this is the only case that we reset dimCount to -1
        config.SetMultiValued("e", true);
        config.SetHierarchical("e", false);
        config.SetRequireDimCount("e", false);

        // case 5: dimension "f" that it is non-hierarchical and non-multiValued and expect returns
        // counts[pathOrd]
        config.SetMultiValued("f", false);
        config.SetHierarchical("f", false);

        // case 6: expect returns counts[pathOrd] for dims with setHierarchical = true
        config.SetHierarchical("g", true);

        // case 7: expect returns counts[pathOrd] for dims with setHierarchical = true
        config.SetHierarchical("g-2", false);

        // case 8: expect returns counts[pathOrd] for dims with setHierarchical = true
        config.SetRequireDimCount("h", true);
        config.SetMultiValued("h", true);

        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("b", "bar"));
            doc.Add(new SortedSetDocValuesFacetField("c", "zoo"));
            doc.Add(new SortedSetDocValuesFacetField("d", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("e", "buzz"));
            doc.Add(new SortedSetDocValuesFacetField("f", "buzze"));
            doc.Add(new SortedSetDocValuesFacetField("g", "buzzel"));
            doc.Add(new SortedSetDocValuesFacetField("g-2", "buzzell"));
            doc.Add(new SortedSetDocValuesFacetField("h", "buzzele"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);
                    AssertEquals("dim=a path=[] value=1 childCount=1\n  foo (1)\n", facets.GetTopChildren(10, "a").ToString());
                    // value for dim b should be 1 since it's multivalued but _does_ require dim counts:
                    AssertEquals("dim=b path=[] value=1 childCount=1\n  bar (1)\n", facets.GetTopChildren(10, "b").ToString());
                    AssertEquals("dim=c path=[] value=1 childCount=1\n  zoo (1)\n", facets.GetTopChildren(10, "c").ToString());
                    AssertEquals("dim=d path=[] value=1 childCount=1\n  baz (1)\n", facets.GetTopChildren(10, "d").ToString());
                    // value for dim e should be -1 since it's multivalued but doesn't require dim counts:
                    AssertEquals("dim=e path=[] value=-1 childCount=1\n  buzz (1)\n", facets.GetTopChildren(10, "e").ToString());
                    AssertEquals("dim=f path=[] value=1 childCount=1\n  buzze (1)\n", facets.GetTopChildren(10, "f").ToString());
                    AssertEquals("dim=g path=[] value=1 childCount=1\n  buzzel (1)\n", facets.GetTopChildren(10, "g").ToString());
                    AssertEquals("dim=g-2 path=[] value=1 childCount=1\n  buzzell (1)\n", facets.GetTopChildren(10, "g-2").ToString());
                    AssertEquals("dim=h path=[] value=1 childCount=1\n  buzzele (1)\n", facets.GetTopChildren(10, "h").ToString());

                    // test getAllDims
                    IList<FacetResult> results = facets.GetAllDims(10);
                    AssertEquals(9, results.Count);
                    AssertEquals("dim=a path=[] value=1 childCount=1\n  foo (1)\n", results[0].ToString());
                    AssertEquals("dim=b path=[] value=1 childCount=1\n  bar (1)\n", results[1].ToString());
                    AssertEquals("dim=c path=[] value=1 childCount=1\n  zoo (1)\n", results[2].ToString());
                    AssertEquals("dim=d path=[] value=1 childCount=1\n  baz (1)\n", results[3].ToString());
                    AssertEquals("dim=f path=[] value=1 childCount=1\n  buzze (1)\n", results[4].ToString());
                    AssertEquals("dim=g path=[] value=1 childCount=1\n  buzzel (1)\n", results[5].ToString());
                    AssertEquals("dim=g-2 path=[] value=1 childCount=1\n  buzzell (1)\n", results[6].ToString());
                    AssertEquals("dim=h path=[] value=1 childCount=1\n  buzzele (1)\n", results[7].ToString());
                    AssertEquals("dim=e path=[] value=-1 childCount=1\n  buzz (1)\n", results[8].ToString());

                    // test getTopDims(10, 10) and expect same results from getAllDims(10)
                    IList<FacetResult> allTopDimsResults = facets.GetTopDims(10, 10);
                    AssertEquals(results, allTopDimsResults);

                    // test getTopDims(n, 10)
                    if (allTopDimsResults.Count > 0)
                    {
                        for (int i = 1; i < results.Count; i++)
                        {
                            AssertEquals(results.SubList(0, i), facets.GetTopDims(i, 10));
                        }
                    }
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestBasicHierarchical()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("a", true);
        config.SetRequireDimCount("a", true);
        config.SetMultiValued("c", true);
        config.SetHierarchical("c", true);
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("a", "bar"));
            doc.Add(new SortedSetDocValuesFacetField("a", "zoo"));
            doc.Add(new SortedSetDocValuesFacetField("b", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "bee"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "bif"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "bif", "baf"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "biz"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "biz", "bar"));
            writer.AddDocument(config.Build(doc));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "bif", "baf"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    // since a is not set to be hierarchical but _is_ multivalued, we expect a value of 2
                    // (since two unique docs contain at least one value for this dim):
                    AssertEquals("dim=a path=[] value=2 childCount=3\n  foo (2)\n  bar (1)\n  zoo (1)\n", facets.GetTopChildren(10, "a").ToString());
                    AssertEquals("dim=b path=[] value=1 childCount=1\n  baz (1)\n", facets.GetTopChildren(10, "b").ToString());
                    AssertEquals("dim=c path=[buzz] value=2 childCount=3\n  bif (2)\n  bee (1)\n  biz (1)\n", facets.GetTopChildren(10, "c", "buzz").ToString());
                    AssertEquals("dim=c path=[buzz, bif] value=2 childCount=1\n  baf (2)\n", facets.GetTopChildren(10, "c", "buzz", "bif").ToString());

                    AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 3, 2, new LabelAndValue("bar", 1), new LabelAndValue("foo", 2), new LabelAndValue("zoo", 1));

                    AssertFacetResult(facets.GetAllChildren("c", "buzz"), "c", new string[] { "buzz" }, 3, 2, new LabelAndValue("bee", 1), new LabelAndValue("bif", 2), new LabelAndValue("biz", 1));

                    AssertFacetResult(facets.GetAllChildren("c", "buzz", "bif"), "c", new string[] { "buzz", "bif" }, 1, 2, new LabelAndValue("baf", 2));

                    // test getSpecificValue (and make sure hierarchical dims are supported: LUCENE-10584):
                    AssertEquals(2, facets.GetSpecificValue("c", "buzz"));
                    // should be able to request deeper paths on hierarchical dims:
                    AssertEquals(1, facets.GetSpecificValue("c", "buzz", "bee"));
                    // ... but not on non-hierarchical dims:
                    ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetSpecificValue("a", "foo", "bar)"));
                    // DrillDown:
                    DrillDownQuery q = new DrillDownQuery(config);
                    q.Add("a", "foo");
                    q.Add("b", "baz");
                    TopDocs hits = searcher.Search(q, 1);
                    AssertEquals(1, hits.TotalHits.Value);

                    q = new DrillDownQuery(config);
                    q.Add("c", "buzz", "bif");
                    hits = searcher.Search(q, 2);
                    AssertEquals(2, hits.TotalHits.Value);

                    q = new DrillDownQuery(config);
                    q.Add("c", "buzz", "biz", "bar");
                    hits = searcher.Search(q, 2);
                    AssertEquals(1, hits.TotalHits.Value);
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    // See: LUCENE-10070
    public virtual void TestCountAll()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();

            Document doc = new Document();
            doc.Add(new StringField("id", "0", Field.Store.No));
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            writer.AddDocument(config.Build(doc));

            doc = new Document();
            doc.Add(new StringField("id", "1", Field.Store.No));
            doc.Add(new SortedSetDocValuesFacetField("a", "bar"));
            writer.AddDocument(config.Build(doc));

            writer.DeleteDocuments(new Term("id", "0"));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                Facets facets = new SortedSetDocValuesFacetCounts(state);

                AssertEquals("dim=a path=[] value=1 childCount=1\n  bar (1)\n", facets.GetTopChildren(10, "a").ToString());

                // test getAllChildren
                AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 1, 1, new LabelAndValue("bar", 1));

                // test topNChildren = 0
                Facets finalFacets = facets;
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => finalFacets.GetTopChildren(0, "a"));

                TaskScheduler exec = TestTaskSchedulers.CreateLimited(TestUtil.NextInt(Random(), 2, 6));
                try
                {
                    facets = new ConcurrentSortedSetDocValuesFacetCounts(state, exec);

                    AssertEquals("dim=a path=[] value=1 childCount=1\n  bar (1)\n", facets.GetTopChildren(10, "a").ToString());

                    // test getTopDims in ConcurrentSortedSetDocValuesFacetCounts
                    IList<FacetResult> results = facets.GetAllDims(10);
                    // test getTopDims(10, 10) and expect same results from getAllDims(10)
                    IList<FacetResult> allTopDimsResults = facets.GetTopDims(10, 10);

                    // test getTopDims(n, 10)
                    if (allTopDimsResults.Count > 0)
                    {
                        for (int i = 1; i < results.Count; i++)
                        {
                            AssertEquals(results.SubList(0, i), facets.GetTopDims(i, 10));
                        }
                    }
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestHierarchicalCountAll()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();
            config.SetHierarchical("b", true);

            Document doc = new Document();
            doc.Add(new StringField("id", "0", Field.Store.No));
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("b", "buzz", "bee"));
            writer.AddDocument(config.Build(doc));

            doc = new Document();
            doc.Add(new StringField("id", "1", Field.Store.No));
            doc.Add(new SortedSetDocValuesFacetField("a", "bar"));
            doc.Add(new SortedSetDocValuesFacetField("b", "buzz", "baz"));
            writer.AddDocument(config.Build(doc));

            doc = new Document();
            doc.Add(new StringField("id", "2", Field.Store.No));
            doc.Add(new SortedSetDocValuesFacetField("a", "buz"));
            doc.Add(new SortedSetDocValuesFacetField("b", "bar", "foo"));
            writer.AddDocument(config.Build(doc));

            doc = new Document();
            doc.Add(new StringField("id", "2", Field.Store.No));
            doc.Add(new SortedSetDocValuesFacetField("a", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("b", "bar"));
            writer.AddDocument(config.Build(doc));

            writer.DeleteDocuments(new Term("id", "0"));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                Facets facets = new SortedSetDocValuesFacetCounts(state);

                AssertEquals("dim=a path=[] value=3 childCount=3\n  bar (1)\n  baz (1)\n  buz (1)\n", facets.GetTopChildren(10, "a").ToString());
                AssertEquals("dim=b path=[buzz] value=1 childCount=1\n  baz (1)\n", facets.GetTopChildren(10, "b", "buzz").ToString());

                AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 3, 3, new LabelAndValue("bar", 1), new LabelAndValue("baz", 1), new LabelAndValue("buz", 1));

                AssertFacetResult(facets.GetAllChildren("b"), "b", new string[0], 2, 3, new LabelAndValue("bar", 2), new LabelAndValue("buzz", 1));

                TaskScheduler exec = TestTaskSchedulers.CreateLimited(TestUtil.NextInt(Random(), 2, 6));
                try
                {
                    facets = new ConcurrentSortedSetDocValuesFacetCounts(state, exec);

                    AssertEquals("dim=a path=[] value=3 childCount=3\n  bar (1)\n  baz (1)\n  buz (1)\n", facets.GetTopChildren(10, "a").ToString());
                    AssertEquals("dim=b path=[buzz] value=1 childCount=1\n  baz (1)\n", facets.GetTopChildren(10, "b", "buzz").ToString());

                    // test getTopDims in ConcurrentSortedSetDocValuesFacetCounts
                    IList<FacetResult> results = facets.GetAllDims(10);
                    // test getTopDims(10, 10) and expect same results from getAllDims(10)
                    IList<FacetResult> allTopDimsResults = facets.GetTopDims(10, 10);

                    // test getTopDims(n, 10)
                    if (allTopDimsResults.Count > 0)
                    {
                        for (int i = 1; i < results.Count; i++)
                        {
                            AssertEquals(results.SubList(0, i), facets.GetTopDims(i, 10));
                        }
                    }
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestBasicSingleValued()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetMultiValued("a", false);
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("b", "bar"));
            writer.AddDocument(config.Build(doc));
            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            writer.AddDocument(config.Build(doc));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "baz"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    AssertEquals("dim=a path=[] value=3 childCount=2\n  foo (2)\n  baz (1)\n", facets.GetTopChildren(10, "a").ToString());
                    AssertEquals("dim=b path=[] value=1 childCount=1\n  bar (1)\n", facets.GetTopChildren(10, "b").ToString());
                    AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 2, 3, new LabelAndValue("baz", 1), new LabelAndValue("foo", 2));

                    // DrillDown:
                    DrillDownQuery q = new DrillDownQuery(config);
                    q.Add("a", "foo");
                    q.Add("b", "bar");
                    TopDocs hits = searcher.Search(q, 1);
                    AssertEquals(1, hits.TotalHits.Value);
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestHierarchicalBasicSingleValues()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetHierarchical("c", true);
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "bar"));
            writer.AddDocument(config.Build(doc));
            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("c", "buzz", "buz"));
            writer.AddDocument(config.Build(doc));
            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("c", "buz", "baz"));
            writer.AddDocument(config.Build(doc));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("c", "baz"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    AssertEquals("dim=c path=[buzz] value=2 childCount=2\n  bar (1)\n  buz (1)\n", facets.GetTopChildren(10, "c", "buzz").ToString());
                    AssertEquals("dim=c path=[buzz] value=2 childCount=2\n  bar (1)\n  buz (1)\n", facets.GetTopChildren(10, "c", "buzz").ToString());

                    DrillDownQuery q = new DrillDownQuery(config);
                    q.Add("c", "buzz");
                    TopDocs hits = searcher.Search(q, 1);
                    AssertEquals(2, hits.TotalHits.Value);

                    q = new DrillDownQuery(config);
                    q.Add("c", "buzz", "bar");
                    hits = searcher.Search(q, 1);
                    AssertEquals(1, hits.TotalHits.Value);
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestDrillDownOptions()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetDrillDownTermsIndexing("c", FacetsConfig.DrillDownTermsIndexing.None);
        config.SetDrillDownTermsIndexing("d", FacetsConfig.DrillDownTermsIndexing.DimensionAndFullPath);
        config.SetDrillDownTermsIndexing("e", FacetsConfig.DrillDownTermsIndexing.AllPathsNoDim);
        config.SetDrillDownTermsIndexing("f", FacetsConfig.DrillDownTermsIndexing.FullPathOnly);
        config.SetDrillDownTermsIndexing("g", FacetsConfig.DrillDownTermsIndexing.All);
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("c", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("d", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("e", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("f", "foo"));
            doc.Add(new SortedSetDocValuesFacetField("g", "foo"));
            writer.AddDocument(config.Build(doc));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);
                // Drill down with different indexing configuration options
                DrillDownQuery q = new DrillDownQuery(config);
                q.Add("c");
                TopDocs hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("c", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("d");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("d", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("e");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("e", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("f");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("f", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("g");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("g", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);
            }
        }
    }

    public virtual void TestHierarchicalDrillDownOptions()
    {
        FacetsConfig config = new FacetsConfig();
        config.SetDrillDownTermsIndexing("c", FacetsConfig.DrillDownTermsIndexing.None);
        config.SetDrillDownTermsIndexing("d", FacetsConfig.DrillDownTermsIndexing.DimensionAndFullPath);
        config.SetDrillDownTermsIndexing("e", FacetsConfig.DrillDownTermsIndexing.AllPathsNoDim);
        config.SetDrillDownTermsIndexing("f", FacetsConfig.DrillDownTermsIndexing.FullPathOnly);
        config.SetDrillDownTermsIndexing("g", FacetsConfig.DrillDownTermsIndexing.All);
        config.SetHierarchical("c", true);
        config.SetHierarchical("d", true);
        config.SetHierarchical("e", true);
        config.SetHierarchical("f", true);
        config.SetHierarchical("g", true);
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("c", "biz", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("d", "biz", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("e", "biz", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("f", "biz", "baz"));
            doc.Add(new SortedSetDocValuesFacetField("g", "biz", "baz"));
            writer.AddDocument(config.Build(doc));
            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);
                // Drill down with different indexing configuration options
                DrillDownQuery q = new DrillDownQuery(config);
                q.Add("c");
                TopDocs hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("c", "biz");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("c", "biz", "baz");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("c", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("d");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("d", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("d", "biz");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("d", "biz", "baz");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("e");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("e", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("e", "biz");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("e", "biz", "baz");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("f");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("f", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("f", "biz");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("f", "biz", "baz");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("g");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("g", "foo");
                hits = searcher.Search(q, 1);
                AssertEquals(0, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("g", "biz");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);

                q = new DrillDownQuery(config);
                q.Add("g", "biz", "baz");
                hits = searcher.Search(q, 1);
                AssertEquals(1, hits.TotalHits.Value);
            }
        }
    }

    // LUCENE-5090
    public virtual void TestStaleState()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo"));
            writer.AddDocument(config.Build(doc));

            using (IndexReader r = writer.GetReader())
            {
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(r, config);

                doc = new Document();
                doc.Add(new SortedSetDocValuesFacetField("a", "bar"));
                writer.AddDocument(config.Build(doc));

                doc = new Document();
                doc.Add(new SortedSetDocValuesFacetField("a", "baz"));
                writer.AddDocument(config.Build(doc));

                using (IndexReader r2 = writer.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(r2);

                    FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

                    ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => new SortedSetDocValuesFacetCounts(state, c));
                }
            }
        }
    }

    // LUCENE-5333
    public virtual void TestSparseFacets()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo1"));
            writer.AddDocument(config.Build(doc));

            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo2"));
            doc.Add(new SortedSetDocValuesFacetField("b", "bar1"));
            writer.AddDocument(config.Build(doc));

            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo3"));
            doc.Add(new SortedSetDocValuesFacetField("b", "bar2"));
            doc.Add(new SortedSetDocValuesFacetField("c", "baz1"));
            doc.Add(new SortedSetDocValuesFacetField("d", "biz1"));
            writer.AddDocument(config.Build(doc));

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("d", "biz2"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    // Ask for top 10 labels for any dims that have counts:
                    IList<FacetResult> results = facets.GetAllDims(10);

                    AssertEquals(4, results.Count);
                    AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n  foo2 (1)\n  foo3 (1)\n", results[0].ToString());
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  bar1 (1)\n  bar2 (1)\n", results[1].ToString());
                    AssertEquals("dim=d path=[] value=2 childCount=2\n  biz1 (1)\n  biz2 (1)\n", results[2].ToString());
                    AssertEquals("dim=c path=[] value=1 childCount=1\n  baz1 (1)\n", results[3].ToString());

                    // test getAllDims with topN = 1, sort by dim names when values are equal
                    IList<FacetResult> top1results = facets.GetAllDims(1);
                    AssertEquals(4, results.Count);
                    AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n", top1results[0].ToString());
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  bar1 (1)\n", top1results[1].ToString());
                    AssertEquals("dim=d path=[] value=2 childCount=2\n  biz1 (1)\n", top1results[2].ToString());
                    AssertEquals("dim=c path=[] value=1 childCount=1\n  baz1 (1)\n", top1results[3].ToString());

                    // test getTopDims(1, 1)
                    IList<FacetResult> topDimsResults1 = facets.GetTopDims(1, 1);
                    AssertEquals(1, topDimsResults1.Count);
                    AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n", topDimsResults1[0].ToString());

                    // test top 2 dims that have the same counts, expect to sort by dim names
                    IList<FacetResult> topDimsResults2 = facets.GetTopDims(3, 2);
                    AssertEquals(3, topDimsResults2.Count);
                    AssertEquals("dim=a path=[] value=3 childCount=3\n  foo1 (1)\n  foo2 (1)\n", topDimsResults2[0].ToString());
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  bar1 (1)\n  bar2 (1)\n", topDimsResults2[1].ToString());
                    AssertEquals("dim=d path=[] value=2 childCount=2\n  biz1 (1)\n  biz2 (1)\n", topDimsResults2[2].ToString());

                    AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 3, 3, new LabelAndValue("foo1", 1), new LabelAndValue("foo2", 1), new LabelAndValue("foo3", 1));

                    AssertFacetResult(facets.GetAllChildren("b"), "b", new string[0], 2, 2, new LabelAndValue("bar1", 1), new LabelAndValue("bar2", 1));

                    AssertFacetResult(facets.GetAllChildren("c"), "c", new string[0], 1, 1, new LabelAndValue("baz1", 1));

                    AssertFacetResult(facets.GetAllChildren("d"), "d", new string[0], 2, 2, new LabelAndValue("biz1", 1), new LabelAndValue("biz2", 1));

                    ICollection<IAccountable> resources = state.GetChildResources();
                    AssertTrue(state.ToString().Contains(FacetsConfig.DefaultIndexFieldName));
                    if (searcher.IndexReader.Leaves.Count > 1)
                    {
                        AssertTrue(state.RamBytesUsed > 0);
                        AssertFalse(resources.IsEmpty());
                        AssertTrue(resources.ToString().Contains(FacetsConfig.DefaultIndexFieldName));
                    }
                    else
                    {
                        AssertEquals(0, state.RamBytesUsed);
                        AssertTrue(resources.IsEmpty());
                    }
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestHierarchicalSparseFacets()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();
            config.SetHierarchical("d", true);
            config.SetHierarchical("e", true);

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("d", "foo", "bar"));
            writer.AddDocument(config.Build(doc));

            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("d", "foo", "baz"));
            writer.AddDocument(config.Build(doc));

            if (Random().NextBoolean())
            {
                writer.Commit();
            }

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("e", "biz", "baz"));
            writer.AddDocument(config.Build(doc));

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    // Ask for top 10 labels for any dims that have counts:
                    IList<FacetResult> results = facets.GetAllDims(10);

                    AssertEquals(2, results.Count);
                    AssertEquals("dim=d path=[] value=2 childCount=1\n  foo (2)\n", results[0].ToString());
                    AssertEquals("dim=e path=[] value=1 childCount=1\n  biz (1)\n", results[1].ToString());

                    // test getTopDims(1, 1)
                    IList<FacetResult> topDimsResults1 = facets.GetTopDims(1, 1);
                    AssertEquals(1, topDimsResults1.Count);
                    AssertEquals("dim=d path=[] value=2 childCount=1\n  foo (2)\n", results[0].ToString());
                    AssertFacetResult(facets.GetAllChildren("d", "foo"), "d", new string[] { "foo" }, 2, 2, new LabelAndValue("bar", 1), new LabelAndValue("baz", 1));
                    AssertFacetResult(facets.GetAllChildren("d"), "d", new string[0], 1, 2, new LabelAndValue("foo", 2));

                    ICollection<IAccountable> resources = state.GetChildResources();
                    AssertTrue(state.ToString().Contains(FacetsConfig.DefaultIndexFieldName));
                    if (searcher.IndexReader.Leaves.Count > 1)
                    {
                        AssertTrue(state.RamBytesUsed > 0);
                        AssertFalse(resources.IsEmpty());
                        AssertTrue(resources.ToString().Contains(FacetsConfig.DefaultIndexFieldName));
                    }
                    else
                    {
                        AssertEquals(0, state.RamBytesUsed);
                        AssertTrue(resources.IsEmpty());
                    }
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestSomeSegmentsMissing()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo1"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            doc = new Document();
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo2"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    // Ask for top 10 labels for any dims that have counts:
                    AssertEquals("dim=a path=[] value=2 childCount=2\n  foo1 (1)\n  foo2 (1)\n", facets.GetTopChildren(10, "a").ToString());
                    AssertFacetResult(facets.GetAllChildren("a"), "a", new string[0], 2, 2, new LabelAndValue("foo1", 1), new LabelAndValue("foo2", 1));
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestHierarchicalSomeSegmentsMissing()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();
            config.SetHierarchical("b", true);
            config.SetMultiValued("b", true);

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo1"));
            doc.Add(new SortedSetDocValuesFacetField("b", "foo", "bar"));
            doc.Add(new SortedSetDocValuesFacetField("b", "boo", "buzzz"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            doc = new Document();
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("a", "foo2"));
            doc.Add(new SortedSetDocValuesFacetField("b", "foo", "buzz"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            // NRT open
            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                // Per-top-reader state:
                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);

                    // Ask for top 10 labels for any dims that have counts:
                    AssertEquals("dim=a path=[] value=2 childCount=2\n  foo1 (1)\n  foo2 (1)\n", facets.GetTopChildren(10, "a").ToString());
                    AssertEquals("dim=b path=[] value=2 childCount=2\n  foo (2)\n  boo (1)\n", facets.GetTopChildren(10, "b").ToString());
                    AssertEquals("dim=b path=[foo] value=2 childCount=2\n  bar (1)\n  buzz (1)\n", facets.GetTopChildren(10, "b", "foo").ToString());
                    AssertFacetResult(facets.GetAllChildren("b"), "b", new string[0], 2, 2, new LabelAndValue("boo", 1), new LabelAndValue("foo", 2));
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestRandom()
    {
        int fullIterations = LuceneTestCase.TestNightly ? 20 : 3;
        for (int fullIter = 0; fullIter < fullIterations; fullIter++)
        {
            string[] tokens = GetRandomTokens(10);

            using (Directory indexDir = NewDirectory())
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), indexDir))
            {
                FacetsConfig config = new FacetsConfig();
                int numDocs = AtLeast(1000);
                // Most of the time allow up to 7 dims per doc, but occasionally limit all docs to a single
                // dim:
                int numDims;
                if (Random().NextInt(10) < 8)
                {
                    numDims = TestUtil.NextInt(Random(), 1, 7);
                }
                else
                {
                    numDims = 1;
                }

                IList<TestDoc> testDocs = GetRandomDocs(tokens, numDocs, numDims);
                foreach (TestDoc testDoc in testDocs)
                {
                    Document doc = new Document();
                    doc.Add(NewStringField("content", testDoc.Content, Field.Store.No));
                    for (int j = 0; j < numDims; j++)
                    {
                        if (testDoc.Dims[j] != null)
                        {
                            doc.Add(new SortedSetDocValuesFacetField("dim" + j, testDoc.Dims[j]));
                        }
                    }

                    w.AddDocument(config.Build(doc));
                }

                // NRT open
                using (IndexReader r = w.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(r);

                    // Per-top-reader state:
                    SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);
                    TaskScheduler exec = RandomExecutorServiceOrNull();
                    try
                    {
                        int iters = AtLeast(100);
                        for (int iter = 0; iter < iters; iter++)
                        {
                            string searchToken = tokens[Random().NextInt(tokens.Length)];
                            if (Verbose)
                            {
                                JavaSystem.Out.Println("\nTEST: iter content=" + searchToken);
                            }

                            FacetsCollector fc = FacetsCollectorManager.Search(searcher, new TermQuery(new Term("content", searchToken)), 10, new FacetsCollectorManager()).FacetsCollector;
                            Facets facets;
                            if (exec != null)
                            {
                                facets = new ConcurrentSortedSetDocValuesFacetCounts(state, fc, exec);
                            }
                            else
                            {
                                facets = new SortedSetDocValuesFacetCounts(state, fc);
                            }

                            // Slow, yet hopefully bug-free, faceting:
                            Dictionary<string, int>[] expectedCounts = new Dictionary<string, int>[numDims];
                            Arrays.SetAll(expectedCounts, _ => new Dictionary<string, int>());

                            foreach (TestDoc doc in testDocs)
                            {
                                if (doc.Content.Equals(searchToken))
                                {
                                    for (int j = 0; j < numDims; j++)
                                    {
                                        if (doc.Dims[j] != null)
                                        {
                                            expectedCounts[j].Merge(doc.Dims[j], 1, (a, b) => a + b);
                                        }
                                    }
                                }
                            }

                            IList<FacetResult> expected = new List<FacetResult>();
                            for (int i = 0; i < numDims; i++)
                            {
                                IList<LabelAndValue> labelValues = new List<LabelAndValue>();
                                int totCount = 0;
                                foreach (KeyValuePair<string, int> ent in expectedCounts[i].GetEntrySet())
                                {
                                    labelValues.Add(new LabelAndValue(ent.Key, ent.Value));
                                    totCount += ent.Value;
                                }

                                SortLabelValues(labelValues);
                                if (totCount > 0)
                                {
                                    expected.Add(new FacetResult("dim" + i, new string[0], totCount, labelValues.ToArray(), labelValues.Count));
                                }
                            }

                            // Sort by highest value, tie-break by value:
                            SortFacetResults(expected);

                            IList<FacetResult> actual = facets.GetAllDims(10);
                            // Messy: fixup ties
                            // sortTies(actual);
                            AssertEquals(expected, actual);

                            // test getTopDims(1, 10)
                            if (actual.Count > 0)
                            {
                                IList<FacetResult> topDimsResults1 = facets.GetTopDims(1, 10);
                                AssertEquals(actual[0], topDimsResults1[0]);
                            }
                        }
                    }
                    finally
                    {
                        // TaskScheduler requires no shutdown
                    }
                }
            }
        }
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRandomHierarchicalFlatMix()
    {
        int fullIterations = LuceneTestCase.TestNightly ? 20 : 3;
        for (int fullIter = 0; fullIter < fullIterations; fullIter++)
        {
            string[] tokens = GetRandomTokens(10);

            using (Directory indexDir = NewDirectory())
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), indexDir))
            {
                FacetsConfig config = new FacetsConfig();
                int numDocs = AtLeast(1000);
                // Most of the time allow up to 7 dims per doc, but occasionally limit all docs to a single
                // dim:
                int numDims;
                if (Random().NextInt(10) < 8)
                {
                    numDims = TestUtil.NextInt(Random(), 1, 7);
                }
                else
                {
                    numDims = 1;
                }

                bool[] hierarchicalDims = new bool[numDims];
                for (int i = 0; i < numDims; i++)
                {
                    bool isHierarchicalDim = Random().NextBoolean();
                    config.SetHierarchical("dim" + i, isHierarchicalDim);
                    hierarchicalDims[i] = isHierarchicalDim;
                }

                IList<TestDoc> testDocs = GetRandomDocs(tokens, numDocs, numDims);
                IList<HashSet<SortedSetDocValuesFacetField>> testDocFacets = new List<HashSet<SortedSetDocValuesFacetField>>();
                foreach (TestDoc testDoc in testDocs)
                {
                    Document doc = new Document();
                    HashSet<SortedSetDocValuesFacetField> docFacets = new HashSet<SortedSetDocValuesFacetField>();
                    doc.Add(NewStringField("content", testDoc.Content, Field.Store.No));
                    for (int i = 0; i < numDims; i++)
                    {
                        if (hierarchicalDims[i])
                        {
                            int pathLength;
                            if (numDims == 1)
                            {
                                pathLength = 1;
                            }
                            else
                            {
                                pathLength = Random().NextInt(numDims - 1) + 1;
                            }

                            IList<string> path = new List<string>();
                            for (int j = 0; j < pathLength; j++)
                            {
                                if (testDoc.Dims[j] != null)
                                {
                                    path.Add(testDoc.Dims[j]);
                                }
                            }

                            doc.Add(new SortedSetDocValuesFacetField("dim" + i, path.ToArray()));
                            for (int j = 0; j < path.Count; j++)
                            {
                                docFacets.Add(new SortedSetDocValuesFacetField("dim" + i, path.SubList(0, j + 1).ToArray()));
                            }
                        }
                        else if (testDoc.Dims[i] != null)
                        {
                            doc.Add(new SortedSetDocValuesFacetField("dim" + i, testDoc.Dims[i]));
                            docFacets.Add(new SortedSetDocValuesFacetField("dim" + i, testDoc.Dims[i]));
                        }
                    }

                    testDocFacets.Add(docFacets);
                    w.AddDocument(config.Build(doc));
                }

                // NRT open
                using (IndexReader r = w.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(r);

                    // Per-top-reader state:
                    SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);
                    TaskScheduler exec = RandomExecutorServiceOrNull();
                    try
                    {
                        int iters = AtLeast(100);
                        for (int iter = 0; iter < iters; iter++)
                        {
                            string searchToken = tokens[Random().NextInt(tokens.Length)];
                            if (Verbose)
                            {
                                JavaSystem.Out.Println("\nTEST: iter content=" + searchToken);
                            }

                            FacetsCollector fc = FacetsCollectorManager.Search(searcher, new TermQuery(new Term("content", searchToken)), 10, new FacetsCollectorManager()).FacetsCollector;
                            Facets facets;
                            if (exec != null)
                            {
                                facets = new ConcurrentSortedSetDocValuesFacetCounts(state, fc, exec);
                            }
                            else
                            {
                                facets = new SortedSetDocValuesFacetCounts(state, fc);
                            }
                            // Slow, yet hopefully bug-free, faceting:
                            Dictionary<string, FacetResult> expectedResults = new Dictionary<string, FacetResult>();

                            for (int i = 0; i < testDocs.Count; i++)
                            {
                                TestDoc doc = testDocs[i];
                                if (doc.Content.Equals(searchToken))
                                {
                                    // goes through all facets paths in the doc
                                    foreach (SortedSetDocValuesFacetField facetField in testDocFacets[i])
                                    {
                                        string[] path = facetField.Path;
                                        string parentDimPathString;
                                        if (path.Length == 1)
                                        {
                                            parentDimPathString = facetField.Dim;
                                        }
                                        else
                                        {
                                            parentDimPathString = facetField.Dim + FacetsConfig.DelimChar + FacetsConfig.PathToString(path, path.Length - 1);
                                        }

                                        FacetResult result = expectedResults.GetValueOrDefault(parentDimPathString);
                                        if (result == null)
                                        {
                                            string[] resultPath = new string[path.Length - 1];
                                            Array.Copy(path, 0, resultPath, 0, resultPath.Length);
                                            result = new FacetResult(facetField.Dim, resultPath, 0, new LabelAndValue[0], 0);
                                        }

                                        string child = path[path.Length - 1];
                                        LabelAndValue[] labelAndValues = result.LabelValues;
                                        bool containsChild = false;
                                        for (int k = 0; k < labelAndValues.Length; k++)
                                        {
                                            if (labelAndValues[k].Label.Equals(child))
                                            {
                                                containsChild = true;
                                                labelAndValues[k] = new LabelAndValue(labelAndValues[k].Label, labelAndValues[k].Value.IntValue + 1);
                                                break;
                                            }
                                        }

                                        LabelAndValue[] newLabelAndValues;
                                        int childCount = result.ChildCount;
                                        if (containsChild == false)
                                        {
                                            newLabelAndValues = new LabelAndValue[labelAndValues.Length + 1];
                                            Array.Copy(labelAndValues, 0, newLabelAndValues, 0, labelAndValues.Length);
                                            newLabelAndValues[newLabelAndValues.Length - 1] = new LabelAndValue(child, 1);
                                            childCount++;
                                        }
                                        else
                                        {
                                            newLabelAndValues = labelAndValues;
                                        }

                                        Array.Sort(newLabelAndValues, Comparer<LabelAndValue>.Create((o1, o2) =>
                                        {
                                            if (o1.Value.Equals(o2.Value))
                                            {
                                                return new BytesRef(o1.Label).CompareTo(new BytesRef(o2.Label));
                                            }
                                            else
                                            {
                                                return o2.Value.IntValue - o1.Value.IntValue;
                                            }
                                        }));
                                        FacetResult newResult = new FacetResult(result.Dim, result.Path, 0, newLabelAndValues, childCount);
                                        expectedResults.Put(parentDimPathString, newResult);
                                    }
                                }
                            }

                            // second pass to update values
                            for (int i = 0; i < testDocs.Count; i++)
                            {
                                TestDoc doc = testDocs[i];
                                if (doc.Content.Equals(searchToken))
                                {
                                    HashSet<string> dimsCounted = new HashSet<string>();
                                    foreach (SortedSetDocValuesFacetField facetField in testDocFacets[i])
                                    {
                                        string dimPathString = FacetsConfig.PathToString(facetField.Dim, facetField.Path);
                                        FacetResult result = expectedResults.GetValueOrDefault(dimPathString);
                                        FacetResult dimResult = expectedResults.GetValueOrDefault(facetField.Dim);
                                        if (result != null)
                                        {
                                            expectedResults.Put(dimPathString, new FacetResult(result.Dim, result.Path, result.Value.IntValue + 1, result.LabelValues, result.ChildCount));
                                        }

                                        if (dimResult != null && dimsCounted.Add(facetField.Dim))
                                        {
                                            expectedResults.Put(facetField.Dim, new FacetResult(dimResult.Dim, dimResult.Path, dimResult.Value.IntValue + 1, dimResult.LabelValues, dimResult.ChildCount));
                                        }
                                    }
                                }
                            }

                            IList<FacetResult> expected = new List<FacetResult>(expectedResults.Values());

                            IList<FacetResult> expectedAllDims = new List<FacetResult>();
                            foreach (FacetResult result in expected)
                            {
                                if (result.Path.Length == 0)
                                {
                                    expectedAllDims.Add(result);
                                    if (expectedAllDims.Count >= 10)
                                    {
                                        break;
                                    }
                                }
                            }

                            SortFacetResults(expectedAllDims);

                            IList<FacetResult> actualAllDims = facets.GetAllDims(10);

                            AssertEquals(expectedAllDims, actualAllDims);

                            // test getTopDims(n, 10)
                            if (actualAllDims.Count > 0)
                            {
                                for (int i = 1; i < actualAllDims.Count; i++)
                                {
                                    AssertEquals(actualAllDims.SubList(0, i), facets.GetTopDims(i, 10));
                                }
                            }

                            // Dfs through top children
                            foreach (FacetResult dimResult in actualAllDims)
                            {
                                if (config.GetDimConfig(dimResult.Dim).Hierarchical)
                                {
                                    ArrayDeque<string[]> stack = new ArrayDeque<string[]>();
                                    foreach (LabelAndValue labelAndValue in dimResult.LabelValues)
                                    {
                                        string[] path = new string[1];
                                        path[0] = labelAndValue.Label;
                                        stack.Add(path);
                                    }
                                    while (stack.IsEmpty == false)
                                    {
                                        string[] currPath = stack.Pop();
                                        FacetResult expectedResult = GetFacetResultForPath(expected, dimResult.Dim, currPath);
                                        FacetResult actualResult = facets.GetTopChildren(10, dimResult.Dim, currPath);
                                        try
                                        {
                                            AssertEquals(expectedResult, actualResult);
                                            // test getAllChildren
                                            FacetResult allChildrenResult = facets.GetAllChildren(dimResult.Dim, currPath);
                                            if (expectedResult != null && allChildrenResult != null)
                                            {
                                                // sort actual allChildrenResult labels by value, count (since
                                                // we have no insight into the ordinals assigned to the values, we resort)
                                                Array.Sort(allChildrenResult.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
                                                {
                                                    int cmp = string.CompareOrdinal(a.Label, b.Label); // low-to-high
                                                    if (cmp == 0)
                                                    {
                                                        cmp = b.Value.LongValue.CompareTo(a.Value.LongValue); // low-to-high
                                                    }

                                                    return cmp;
                                                }));
                                                // also sort expected labels by value to match the sorting behavior of
                                                // getAllChildren
                                                Array.Sort(expectedResult.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
                                                {
                                                    int cmp = string.CompareOrdinal(a.Label, b.Label); // low-to-high
                                                    if (cmp == 0)
                                                    {
                                                        cmp = b.Value.LongValue.CompareTo(a.Value.LongValue); // low-to-high
                                                    }

                                                    return cmp;
                                                }));
                                                AssertEquals(expectedResult, allChildrenResult);
                                            }
                                        }
                                        catch (Xunit.Sdk.XunitException)
                                        {
                                            JavaSystem.Out.Println(iter);
                                            JavaSystem.Out.Println(config.GetDimConfig(dimResult.Dim).Hierarchical);
                                            throw;
                                        }

                                        if (actualResult != null)
                                        {
                                            foreach (LabelAndValue labelAndValue in actualResult.LabelValues)
                                            {
                                                string[] path = new string[currPath.Length + 1];
                                                Array.Copy(currPath, 0, path, 0, currPath.Length);
                                                path[path.Length - 1] = labelAndValue.Label;
                                                stack.Add(path);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        // TaskScheduler requires no shutdown
                    }
                }
            }
        }
    }

    private static FacetResult GetFacetResultForPath(IList<FacetResult> allPaths, string dim, string[] path)
    {
        foreach (FacetResult result in allPaths)
        {
            if (path.Length == 0)
            {
                if (result.Path.Length == 0 && result.Dim.Equals(dim))
                {
                    return result;
                }
            }
            else
            {
                bool isEqualPath = true;
                if (path.Length != result.Path.Length)
                {
                    isEqualPath = false;
                }
                else
                {
                    for (int i = 0; i < path.Length; i++)
                    {
                        if (path[i].Equals(result.Path[i]) == false)
                        {
                            isEqualPath = false;
                            break;
                        }
                    }
                }

                if (isEqualPath && result.Dim.Equals(dim))
                {
                    return result;
                }
            }
        }

        return null;
    }

    public virtual void TestNonExistentDimension()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("foo", "bar"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);
                    FacetResult result = facets.GetTopChildren(5, "non-existent dimension");

                    // make sure the result is null (and no exception was thrown)
                    AssertNull(result);
                    result = facets.GetAllChildren("non-existent dimension");
                    AssertNull(result);
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestHierarchicalNonExistentDimension()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();
            config.SetHierarchical("fizz", true);

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("foo", "bar"));
            doc.Add(new SortedSetDocValuesFacetField("fizz", "buzz", "baz"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);
                    FacetResult result = facets.GetTopChildren(5, "non-existent dimension");

                    // make sure the result is null (and no exception was thrown)
                    AssertNull(result);
                    result = facets.GetAllChildren("non-existent dimension");
                    AssertNull(result);

                    ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(5, "non-existent dimension", "with a path"));
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    public virtual void TestHierarchicalNonExistentPath()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
        {
            FacetsConfig config = new FacetsConfig();
            config.SetHierarchical("fizz", true);

            Document doc = new Document();
            doc.Add(new SortedSetDocValuesFacetField("fizz", "buzz", "baz"));
            writer.AddDocument(config.Build(doc));
            writer.Commit();

            using (IndexReader r = writer.GetReader())
            {
                IndexSearcher searcher = NewSearcher(r);

                SortedSetDocValuesReaderState state = new DefaultSortedSetDocValuesReaderState(searcher.IndexReader, config);

                TaskScheduler exec = RandomExecutorServiceOrNull();
                try
                {
                    Facets facets = GetAllFacets(searcher, state, exec);
                    FacetResult result = facets.GetTopChildren(5, "fizz", "fake", "path");

                    // make sure the result is null (and no exception was thrown)
                    AssertNull(result);
                    result = facets.GetAllChildren("fizz", "fake", "path");
                    AssertNull(result);
                }
                finally
                {
                    // TaskScheduler requires no shutdown
                }
            }
        }
    }

    private static Facets GetAllFacets(IndexSearcher searcher, SortedSetDocValuesReaderState state, TaskScheduler exec)
    {
        if (Random().NextBoolean())
        {
            FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            if (exec != null)
            {
                return new ConcurrentSortedSetDocValuesFacetCounts(state, c, exec);
            }
            else
            {
                return new SortedSetDocValuesFacetCounts(state, c);
            }
        }
        else if (exec != null)
        {
            return new ConcurrentSortedSetDocValuesFacetCounts(state, exec);
        }
        else
        {
            return new SortedSetDocValuesFacetCounts(state);
        }
    }

    private TaskScheduler RandomExecutorServiceOrNull()
    {
        if (Random().NextBoolean())
        {
            return null;
        }
        else
        {
            return TestTaskSchedulers.CreateLimited(TestUtil.NextInt(Random(), 2, 6));
        }
    }
}
