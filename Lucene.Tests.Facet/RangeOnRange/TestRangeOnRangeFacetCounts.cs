using Lucene.Documents;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Documents.DoubleRange;
using static Lucene.Documents.LongRange;

namespace Lucene.Facet.RangeOnRange;

public class TestRangeOnRangeFacetCounts : FacetTestCase
{
    public virtual void TestBasicSingleDimLong()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", LongArray(0L), LongArray(10L));
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            SetLongRangeValue(field, l, 10L + l);
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        SetLongRangeValue(field, long.MaxValue - 10L, long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, true));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=32 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (19)\n  90 or above (20)\n  over 1000 (1)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=32 childCount=5\n  90 or above (20)\n  over 90 (19)\n  less than or equal to 10 (11)\n  less than 10 (10)\n", result.ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestBasicMultiDimLong()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        long[] min = LongArray(0L, 1L, 2L);
        long[] max = LongArray(10L, 11L, 12L);
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", min, max);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            SetLongRangeValue(field, LongArray(l, l + 1L, l + 2L), LongArray(l + 10L, l + 11L, l + 12L));
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        long[] infMin = LongArray(long.MaxValue - 12L, long.MaxValue - 11L, long.MaxValue - 10L);
        long[] infMax = LongArray(long.MaxValue - 2L, long.MaxValue - 1L, long.MaxValue);
        SetLongRangeValue(field, infMin, infMax);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", LongArray(0L, 1L, 2L), LongArray(8L, 9L, 10L)), new LongRange("a bit over 10", LongArray(0L, 1L, 2L), LongArray(10L, 11L, 12L)), new LongRange("a bit under 90", LongArray(88L, 89L, 90L), LongArray(100L, 101L, 102L)), new LongRange("over 90", LongArray(90L, 91L, 92L), LongArray(100L, 101L, 102L)), new LongRange("over 1000", LongArray(1000L, 1001L, 1002L), LongArray(long.MaxValue - 2L, long.MaxValue - 1L, long.MaxValue)));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=34 childCount=5\n  less than 10 (9)\n  a bit over 10 (11)\n  a bit under 90 (22)\n  over 90 (20)\n  over 1000 (1)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=34 childCount=5\n  a bit under 90 (22)\n  over 90 (20)\n  a bit over 10 (11)\n  less than 10 (9)\n", result.ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestLongGetAllDimsSingleDim()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", LongArray(0L), LongArray(10L));
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            SetLongRangeValue(field, l, 10L + l);
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        SetLongRangeValue(field, long.MaxValue - 10L, long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, true));

        IList<FacetResult> result = facets.GetAllDims(10);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=32 childCount=5\n  90 or above (20)\n  over 90 (19)\n  less than or equal to 10 (11)\n  less than 10 (10)\n  over 1000 (1)\n", result[0].ToString());

        // test getAllDims(1)
        result = facets.GetAllDims(1);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=32 childCount=5\n  90 or above (20)\n", result[0].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> topNDimsResult = facets.GetTopDims(1, 1);
        AssertEquals(result, topNDimsResult);

        // test getTopDims(0, 1)
        topNDimsResult = facets.GetTopDims(0, 1);
        AssertEquals(0, topNDimsResult.Count);

        // test getAllDims(0)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestGetAllDimsMultiDim()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        long[] min = LongArray(0L, 1L, 2L);
        long[] max = LongArray(10L, 11L, 12L);
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", min, max);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            long[] newMin = LongArray(l, l + 1L, l + 2L);
            long[] newMax = LongArray(l + 10L, l + 11L, l + 12L);
            SetLongRangeValue(field, newMin, newMax);
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        long[] infMin = LongArray(long.MaxValue - 12L, long.MaxValue - 11L, long.MaxValue - 10L);
        long[] infMax = LongArray(long.MaxValue - 2L, long.MaxValue - 1L, long.MaxValue);
        SetLongRangeValue(field, infMin, infMax);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", LongArray(0L, 1L, 2L), LongArray(8L, 9L, 10L)), new LongRange("a bit over 10", LongArray(0L, 1L, 2L), LongArray(10L, 11L, 12L)), new LongRange("a bit under 90", LongArray(88L, 89L, 90L), LongArray(100L, 101L, 102L)), new LongRange("over 90", LongArray(90L, 91L, 92L), LongArray(100L, 101L, 102L)), new LongRange("over 1000", LongArray(1000L, 1001L, 1002L), LongArray(long.MaxValue - 2L, long.MaxValue - 1L, long.MaxValue)));

        IList<FacetResult> result = facets.GetAllDims(10);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=34 childCount=5\n  a bit under 90 (22)\n  over 90 (20)\n  a bit over 10 (11)\n  less than 10 (9)\n  over 1000 (1)\n", result[0].ToString());

        // test getAllDims(1)
        result = facets.GetAllDims(1);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=34 childCount=5\n  a bit under 90 (22)\n", result[0].ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestUselessRangeSingleDim()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LongRange("useless", 7, true, 6, true));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LongRange("useless", 7, true, 7, false));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new DoubleRange("useless", 7.0, true, 6.0, true));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new DoubleRange("useless", 7.0, true, 7.0, false));
    }

    public virtual void TestUselessMultiDimRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LongRange("useless", LongArray(7L, 7L), LongArray(6L, 6L)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LongRange("useless", LongArray(7L, 7L), LongArray(7L, 6L)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new DoubleRange("useless", DoubleArray(7.0, 7.0), DoubleArray(6.0, 6.0)));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new DoubleRange("useless", DoubleArray(7.0, 7.0), DoubleArray(7.0, 6.0)));
    }

    public virtual void TestSingleDimLongMinMax()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", LongArray(0L), LongArray(10L));
        doc.Add(field);
        SetLongRangeValue(field, long.MinValue, long.MinValue + 10L);
        w.AddDocument(doc);
        SetLongRangeValue(field, 0L, 10L);
        w.AddDocument(doc);
        SetLongRangeValue(field, long.MaxValue - 10L, long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("min", long.MinValue, true, long.MinValue, true), new LongRange("max", long.MaxValue, true, long.MaxValue, true), new LongRange("all0", long.MinValue, true, long.MaxValue, true), new LongRange("all1", long.MinValue, false, long.MaxValue, true), new LongRange("all2", long.MinValue, true, long.MaxValue, false), new LongRange("all3", long.MinValue, false, long.MaxValue, false));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=3 childCount=6\n  min (1)\n  max (1)\n  all0 (3)\n  all1 (3)\n  all2 (3)\n  all3 (3)\n", result.ToString());

        result = facets.GetTopChildren(5, "field");
        AssertEquals("dim=field path=[] value=3 childCount=6\n  all0 (3)\n  all1 (3)\n  all2 (3)\n  all3 (3)\n  max (1)\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestMultiDimLongMinMax()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", LongArray(0L, 1L), LongArray(1L, 2L));
        doc.Add(field);
        SetLongRangeValue(field, LongArray(long.MinValue, long.MinValue), LongArray(long.MinValue + 10L, long.MinValue + 11L));
        w.AddDocument(doc);
        SetLongRangeValue(field, LongArray(0L, 1L), LongArray(10L, 11L));
        w.AddDocument(doc);
        SetLongRangeValue(field, LongArray(long.MaxValue - 11L, long.MaxValue - 10L), LongArray(long.MaxValue, long.MaxValue));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("min", LongArray(long.MinValue, long.MinValue), LongArray(long.MinValue, long.MinValue)), new LongRange("max", LongArray(long.MaxValue, long.MaxValue), LongArray(long.MaxValue, long.MaxValue)), new LongRange("all0", LongArray(long.MinValue, long.MinValue), LongArray(long.MinValue, long.MaxValue)), new LongRange("all1", LongArray(long.MinValue, long.MinValue), LongArray(long.MaxValue, long.MinValue)), new LongRange("all2", LongArray(long.MinValue, long.MinValue), LongArray(long.MaxValue, long.MaxValue)));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=3 childCount=5\n  min (1)\n  max (1)\n  all0 (1)\n  all1 (1)\n  all2 (3)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=3 childCount=5\n  all2 (3)\n  all0 (1)\n  all1 (1)\n  max (1)\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestSingleDimOverlappedEndStart()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", LongArray(0L), LongArray(10L));
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            SetLongRangeValue(field, l, 10L + l);
            w.AddDocument(doc);
        }

        SetLongRangeValue(field, long.MaxValue - 10L, long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("0-10", 0L, true, 10L, true), new LongRange("10-20", 10L, true, 20L, true), new LongRange("20-30", 20L, true, 30L, true), new LongRange("30-40", 30L, true, 40L, true));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=41 childCount=4\n  0-10 (11)\n  10-20 (21)\n  20-30 (21)\n  30-40 (21)\n", result.ToString());

        result = facets.GetTopChildren(3, "field");
        AssertEquals("dim=field path=[] value=41 childCount=4\n  10-20 (21)\n  20-30 (21)\n  30-40 (21)\n", result.ToString());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestSingleDimMixedRangeAndNonRangeTaxonomy()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Directory td = NewDirectory();
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(td, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();

        for (long l = 0; l < 100; l++)
        {
            Document doc = new Document();
            // For computing range facet counts:
            doc.Add(new LongRangeDocValuesField("field", LongArray(l), LongArray(l + 10L)));
            // For drill down by numeric range:
            doc.Add(new Lucene.Documents.LongRange("field", LongArray(l), LongArray(l + 10L)));

            if ((l & 3) == 0)
            {
                doc.Add(new FacetField("dim", "a"));
            }
            else
            {
                doc.Add(new FacetField("dim", "b"));
            }

            w.AddDocument(config.Build(tw, doc));
        }

        IndexReader r = w.GetReader();
        TaxonomyReader tr = new DirectoryTaxonomyReader(tw);

        IndexSearcher s = NewSearcher(r, false, false, Concurrency.InterSegment);
        // DrillSideways requires the entire range of docs to be scored at once, so it doesn't support
        // timeouts whose implementation scores one window of doc IDs at a time.
        s.Timeout = null;

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: searcher=" + s);
        }

        DrillSideways ds = new AnonymousDrillSideways(this, config, s, tr);

        // First search, no drill downs:
        DrillDownQuery ddq = new DrillDownQuery(config);
        DrillSideways.DrillSidewaysResult dsr = ds.Search(null, ddq, 10);

        AssertEquals(100, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=100 childCount=2\n  b (75)\n  a (25)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=31 childCount=4\n  90 or above (20)\n  over 90 (19)\n  less than or equal to 10 (11)\n  less than 10 (10)\n", dsr.Facets.GetTopChildren(10, "field").ToString());

        // Second search, drill down on dim=b:
        ddq = new DrillDownQuery(config);
        ddq.Add("dim", "b");
        dsr = ds.Search(null, ddq, 10);

        AssertEquals(75, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=100 childCount=2\n  b (75)\n  a (25)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=23 childCount=4\n  90 or above (15)\n  over 90 (15)\n  less than or equal to 10 (8)\n  less than 10 (7)\n", dsr.Facets.GetTopChildren(10, "field").ToString());

        w.Dispose();
        IOUtils.Dispose(tw, tr, td, r, d);
    }

    private sealed class AnonymousDrillSideways(TestRangeOnRangeFacetCounts pclass, FacetsConfig config, IndexSearcher s, TaxonomyReader tr) : DrillSideways(s, config, tr)
    {
        protected override Facets BuildFacetsResult(FacetsCollector drillDowns, FacetsCollector[] drillSideways, string[] drillSidewaysDims)
        {
            FacetsCollector dimFC = drillDowns;
            FacetsCollector fieldFC = drillDowns;
            if (drillSideways != null)
            {
                for (int i = 0; i < drillSideways.Length; i++)
                {
                    string dim = drillSidewaysDims[i];
                    if (dim.Equals("field"))
                    {
                        fieldFC = drillSideways[i];
                    }
                    else
                    {
                        dimFC = drillSideways[i];
                    }
                }
            }

            Dictionary<string, Facets> byDim = new Dictionary<string, Facets>();
            byDim.Put("field", new LongRangeOnRangeFacetCounts("field", fieldFC, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, false)));
            byDim.Put("dim", pclass.GetTaxonomyFacetCounts(taxoReader, config, dimFC));
            return new MultiFacets(byDim, null);
        }

        protected override bool ScoreSubDocsAtOnce()
        {
            return Random().NextBoolean();
        }
    }

    public virtual void TestMultiDimMixedRangeAndNonRangeTaxonomy()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Directory td = NewDirectory();
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(td, OpenMode.Create);

        FacetsConfig config = new FacetsConfig();

        for (long l = 0; l < 100; l++)
        {
            Document doc = new Document();
            // For computing range facet counts:
            doc.Add(new LongRangeDocValuesField("field", LongArray(l, l + 1L, l + 2L), LongArray(l + 10L, l + 11L, l + 12L)));
            // For drill down by numeric range:
            doc.Add(new Lucene.Documents.LongRange("field", LongArray(l, l + 1L, l + 2L), LongArray(l + 10L, l + 11L, l + 12L)));

            if ((l & 3) == 0)
            {
                doc.Add(new FacetField("dim", "a"));
            }
            else
            {
                doc.Add(new FacetField("dim", "b"));
            }

            w.AddDocument(config.Build(tw, doc));
        }

        IndexReader r = w.GetReader();
        TaxonomyReader tr = new DirectoryTaxonomyReader(tw);

        IndexSearcher s = NewSearcher(r, false, false, Concurrency.InterSegment);
        // DrillSideways requires the entire range of docs to be scored at once, so it doesn't support
        // timeouts whose implementation scores one window of doc IDs at a time.
        s.Timeout = null;

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: searcher=" + s);
        }

        DrillSideways ds = new AnonymousDrillSideways1(this, config, s, tr);

        // First search, no drill downs:
        DrillDownQuery ddq = new DrillDownQuery(config);
        DrillSideways.DrillSidewaysResult dsr = ds.Search(null, ddq, 10);

        AssertEquals(100, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=100 childCount=2\n  b (75)\n  a (25)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=33 childCount=4\n  a bit under 90 (22)\n  over 90 (20)\n  a bit over 10 (11)\n  less than 10 (9)\n", dsr.Facets.GetTopChildren(10, "field").ToString());

        // Second search, drill down on dim=b:
        ddq = new DrillDownQuery(config);
        ddq.Add("dim", "b");
        dsr = ds.Search(null, ddq, 10);

        AssertEquals(75, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=100 childCount=2\n  b (75)\n  a (25)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=25 childCount=4\n  a bit under 90 (17)\n  over 90 (15)\n  a bit over 10 (8)\n  less than 10 (6)\n", dsr.Facets.GetTopChildren(10, "field").ToString());

        w.Dispose();
        IOUtils.Dispose(tw, tr, td, r, d);
    }

    private sealed class AnonymousDrillSideways1(TestRangeOnRangeFacetCounts pclass, FacetsConfig config, IndexSearcher s, TaxonomyReader tr) : DrillSideways(s, config, tr)
    {
        protected override Facets BuildFacetsResult(FacetsCollector drillDowns, FacetsCollector[] drillSideways, string[] drillSidewaysDims)
        {
            FacetsCollector dimFC = drillDowns;
            FacetsCollector fieldFC = drillDowns;
            if (drillSideways != null)
            {
                for (int i = 0; i < drillSideways.Length; i++)
                {
                    string dim = drillSidewaysDims[i];
                    if (dim.Equals("field"))
                    {
                        fieldFC = drillSideways[i];
                    }
                    else
                    {
                        dimFC = drillSideways[i];
                    }
                }
            }

            Dictionary<string, Facets> byDim = new Dictionary<string, Facets>();
            byDim.Put("field", new LongRangeOnRangeFacetCounts("field", fieldFC, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", LongArray(0L, 1L, 2L), LongArray(8L, 9L, 10L)), new LongRange("a bit over 10", LongArray(0L, 1L, 2L), LongArray(10L, 11L, 12L)), new LongRange("a bit under 90", LongArray(88L, 89L, 90L), LongArray(100L, 101L, 102L)), new LongRange("over 90", LongArray(90L, 91L, 92L), LongArray(100L, 101L, 102L)), new LongRange("over 1000", LongArray(1000L, 1001L, 1002L), LongArray(long.MaxValue - 2L, long.MaxValue - 1L, long.MaxValue))));
            byDim.Put("dim", pclass.GetTaxonomyFacetCounts(taxoReader, config, dimFC));
            return new MultiFacets(byDim, null);
        }

        protected override bool ScoreSubDocsAtOnce()
        {
            return Random().NextBoolean();
        }
    }

    public virtual void TestBasicSingleDimDouble()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        DoubleRangeDocValuesField field = new DoubleRangeDocValuesField("field", DoubleArray(0.0), DoubleArray(10.0));
        doc.Add(field);
        for (double l = 0; l < 100; l++)
        {
            SetDoubleRangeValue(field, l, 10.0 + l);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new DoubleRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new DoubleRange("less than 10", 0.0, true, 10.0, false), new DoubleRange("less than or equal to 10", 0.0, true, 10.0, true), new DoubleRange("over 90", 90.0, false, 100.0, false), new DoubleRange("90 or above", 90.0, true, 100.0, false), new DoubleRange("over 1000", 1000.0, false, double.PositiveInfinity, false));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=31 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (19)\n  90 or above (20)\n  over 1000 (0)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=31 childCount=4\n  90 or above (20)\n  over 90 (19)\n  less than or equal to 10 (11)\n  less than 10 (10)\n", result.ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        IOUtils.Dispose(r, d);
    }

    public virtual void TestBasicMultiDimDouble()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        double[] min = DoubleArray(0.0, 1.0, 2.0);
        double[] max = DoubleArray(10.0, 11.0, 12.0);
        DoubleRangeDocValuesField field = new DoubleRangeDocValuesField("field", min, max);
        doc.Add(field);
        for (double l = 0; l < 100; l++)
        {
            SetDoubleRangeValue(field, DoubleArray(l, l + 1.0, l + 2.0), DoubleArray(l + 10.0, l + 11.0, l + 12.0));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new DoubleRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new DoubleRange("less than 10", DoubleArray(0.0, 1.0, 2.0), DoubleArray(8.0, 9.0, 10.0)), new DoubleRange("a bit over 10", DoubleArray(0.0, 1.0, 2.0), DoubleArray(10.0, 11.0, 12.0)), new DoubleRange("a bit under 90", DoubleArray(88.0, 89.0, 90.0), DoubleArray(100.0, 101.0, 102.0)), new DoubleRange("over 90", DoubleArray(90.0, 91.0, 92.0), DoubleArray(100.0, 101.0, 102.0)), new DoubleRange("over 1000", DoubleArray(1000.0, 1001.0, 1002.0), DoubleArray(double.PositiveInfinity - 2.0, double.PositiveInfinity - 1.0, double.PositiveInfinity)));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=33 childCount=5\n  less than 10 (9)\n  a bit over 10 (11)\n  a bit under 90 (22)\n  over 90 (20)\n  over 1000 (0)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=33 childCount=4\n  a bit under 90 (22)\n  over 90 (20)\n  a bit over 10 (11)\n  less than 10 (9)\n", result.ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        IOUtils.Dispose(r, d);
    }

    public virtual void TestRandomSingleDimLongs()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs);
        }

        long[] mins = new long[numDocs];
        long[] maxes = new long[numDocs];
        long minValue = long.MaxValue;
        long maxValue = long.MinValue;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            long min = Random().NextLong();
            long max = Random().NextLong();
            if (min > max)
            {
                long tmp = min;
                min = max;
                max = tmp;
            }

            mins[i] = min;
            maxes[i] = max;
            doc.Add(new LongRangeDocValuesField("field", LongArray(min), LongArray(max)));
            doc.Add(new Lucene.Documents.LongRange("field", LongArray(min), LongArray(max)));
            w.AddDocument(doc);
            minValue = Math.Min(minValue, min);
            maxValue = Math.Max(maxValue, min);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r, false);
        FacetsConfig config = new FacetsConfig();

        int numIters = AtLeast(10);
        for (int iter = 0; iter < numIters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter);
            }

            int numRange = TestUtil.NextInt(Random(), 1, 100);
            LongRange[] ranges = new LongRange[numRange];
            int[] expectedCounts = new int[numRange];
            int[] expectedTopNChildrenCounts = new int[numRange];
            long minAcceptedValue = long.MaxValue;
            long maxAcceptedValue = long.MinValue;
            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                long min;
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    LongRange prevRange = ranges[Random().NextInt(rangeID)];
                    if (Random().NextBoolean())
                    {
                        min = prevRange.Min[0];
                    }
                    else
                    {
                        min = prevRange.Max[0];
                    }
                }
                else
                {
                    min = Random().NextLong();
                }

                long max;
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    LongRange prevRange = ranges[Random().NextInt(rangeID)];
                    if (Random().NextBoolean())
                    {
                        max = prevRange.Min[0];
                    }
                    else
                    {
                        max = prevRange.Max[0];
                    }
                }
                else
                {
                    max = Random().NextLong();
                }

                if (min > max)
                {
                    long x = min;
                    min = max;
                    max = x;
                }

                bool minIncl;
                bool maxIncl;

                // NOTE: max - min >= 0 is here to handle the common overflow case!
                if (max - min >= 0 && max - min < 2)
                {
                    // If max == min or max == min+1, we always do inclusive, else we might pass an empty
                    // range and hit exc from LongRange's ctor:
                    minIncl = true;
                    maxIncl = true;
                }
                else
                {
                    minIncl = Random().NextBoolean();
                    maxIncl = Random().NextBoolean();
                }

                ranges[rangeID] = new LongRange("r" + rangeID, min, minIncl, max, maxIncl);
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + ": " + ranges[rangeID]);
                }

                byte[] queryPackedValue = new byte[2 * sizeof(long)];
                ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(sizeof(long));
                VerifyAndEncode(new long[] { min }, new long[] { max }, queryPackedValue);
                for (int i = 0; i < numDocs; i++)
                {
                    byte[] packedValue = new byte[2 * sizeof(long)];
                    VerifyAndEncode(new long[] { mins[i] }, new long[] { maxes[i] }, packedValue);
                    if (RangeFieldQuery.QueryType.Intersects.Matches(queryPackedValue, packedValue, 1, sizeof(long), comparator))
                    {
                        expectedCounts[rangeID]++;
                        expectedTopNChildrenCounts[rangeID]++;
                        minAcceptedValue = Math.Min(minAcceptedValue, mins[i]);
                        maxAcceptedValue = Math.Max(maxAcceptedValue, maxes[i]);
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchQuery;
            if (Random().NextBoolean())
            {
                fastMatchQuery = Lucene.Documents.LongRange.NewIntersectsQuery("field", new long[] { minAcceptedValue }, new long[] { maxAcceptedValue });
            }
            else
            {
                fastMatchQuery = null;
            }

            Facets facets = new LongRangeOnRangeFacetCounts("field", sfc, RangeFieldQuery.QueryType.Intersects, fastMatchQuery, ranges);
            FacetResult result = facets.GetAllChildren("field");
            AssertEquals(numRange, result.LabelValues.Length);
            FacetResult topNResult = facets.GetTopChildren(numRange, "field");
            Arrays.Sort(expectedTopNChildrenCounts);

            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + " expectedCount=" + expectedCounts[rangeID]);
                }

                LabelAndValue subNode = result.LabelValues[rangeID];
                AssertEquals("r" + rangeID, subNode.Label);
                AssertEquals(expectedCounts[rangeID], subNode.Value.IntValue);
                // test topNChildren and assert topNResults are sorted by count
                if (rangeID < topNResult.LabelValues.Length)
                {
                    LabelAndValue topNsubNode = topNResult.LabelValues[rangeID];
                    AssertEquals(expectedTopNChildrenCounts[numRange - rangeID - 1], topNsubNode.Value.IntValue);
                }

                LongRange range = ranges[rangeID];

                // Test drill-down:
                DrillDownQuery ddq = new DrillDownQuery(config);
                ddq.Add("field", Lucene.Documents.LongRange.NewIntersectsQuery("field", range.Min, range.Max));
                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandomMultiDimLongs()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        int dims = Random().NextInt(2, 5);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs);
        }

        long[][] mins = new long[numDocs][];

        for (int row = 0; row < mins.Length; row++)
        {
            mins[row] = new long[dims];
        }

        long[][] maxes = new long[numDocs][];

        for (int row1 = 0; row1 < maxes.Length; row1++)
        {
            maxes[row1] = new long[dims];
        }

        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            for (int dim = 0; dim < dims; dim++)
            {
                long min = Random().NextLong();
                long max = Random().NextLong();
                if (min > max)
                {
                    long tmp = min;
                    min = max;
                    max = tmp;
                }

                mins[i][dim] = min;
                maxes[i][dim] = max;
            }

            doc.Add(new LongRangeDocValuesField("field", mins[i], maxes[i]));
            doc.Add(new Lucene.Documents.LongRange("field", mins[i], maxes[i]));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r, false);
        FacetsConfig config = new FacetsConfig();

        int numIters = AtLeast(10);
        for (int iter = 0; iter < numIters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter);
            }

            int numRange = TestUtil.NextInt(Random(), 1, 100);
            LongRange[] ranges = new LongRange[numRange];
            int[] expectedCounts = new int[numRange];
            int[] expectedTopNChildrenCounts = new int[numRange];
            long[] minAcceptedValue = new long[dims];
            Arrays.Fill(minAcceptedValue, long.MaxValue);
            long[] maxAcceptedValue = new long[dims];
            Arrays.Fill(maxAcceptedValue, long.MinValue);
            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                long[] min = new long[dims];
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    LongRange prevRange = ranges[Random().NextInt(rangeID)];
                    for (int dim = 0; dim < dims; dim++)
                    {
                        if (Random().NextBoolean())
                        {
                            min[dim] = prevRange.Min[dim];
                        }
                        else
                        {
                            min[dim] = prevRange.Max[dim];
                        }
                    }
                }
                else
                {
                    for (int dim = 0; dim < dims; dim++)
                    {
                        min[dim] = Random().NextLong();
                    }
                }

                long[] max = new long[dims];
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    LongRange prevRange = ranges[Random().NextInt(rangeID)];
                    for (int dim = 0; dim < dims; dim++)
                    {
                        if (Random().NextBoolean())
                        {
                            max[dim] = prevRange.Min[dim];
                        }
                        else
                        {
                            max[dim] = prevRange.Max[dim];
                        }
                    }
                }
                else
                {
                    for (int dim = 0; dim < dims; dim++)
                    {
                        max[dim] = Random().NextLong();
                    }
                }

                for (int dim = 0; dim < dims; dim++)
                {
                    if (min[dim] > max[dim])
                    {
                        long x = min[dim];
                        min[dim] = max[dim];
                        max[dim] = x;
                    }
                }

                ranges[rangeID] = new LongRange("r" + rangeID, min, max);
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + ": " + ranges[rangeID]);
                }

                byte[] queryPackedValue = new byte[2 * sizeof(long) * dims];
                ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(sizeof(long));
                VerifyAndEncode(min, max, queryPackedValue);
                for (int i = 0; i < numDocs; i++)
                {
                    byte[] packedValue = new byte[2 * sizeof(long) * dims];
                    VerifyAndEncode(mins[i], maxes[i], packedValue);
                    if (RangeFieldQuery.QueryType.Intersects.Matches(queryPackedValue, packedValue, dims, sizeof(long), comparator))
                    {
                        expectedCounts[rangeID]++;
                        expectedTopNChildrenCounts[rangeID]++;
                        for (int dim = 0; dim < dims; dim++)
                        {
                            minAcceptedValue[dim] = Math.Min(minAcceptedValue[dim], mins[i][dim]);
                            maxAcceptedValue[dim] = Math.Max(maxAcceptedValue[dim], maxes[i][dim]);
                        }
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchQuery;
            if (Random().NextBoolean())
            {
                fastMatchQuery = Lucene.Documents.LongRange.NewIntersectsQuery("field", minAcceptedValue, maxAcceptedValue);
            }
            else
            {
                fastMatchQuery = null;
            }

            Facets facets = new LongRangeOnRangeFacetCounts("field", sfc, RangeFieldQuery.QueryType.Intersects, fastMatchQuery, ranges);
            FacetResult result = facets.GetAllChildren("field");
            AssertEquals(numRange, result.LabelValues.Length);
            FacetResult topNResult = facets.GetTopChildren(numRange, "field");
            Arrays.Sort(expectedTopNChildrenCounts);

            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + " expectedCount=" + expectedCounts[rangeID]);
                }

                LabelAndValue subNode = result.LabelValues[rangeID];
                AssertEquals("r" + rangeID, subNode.Label);
                AssertEquals(expectedCounts[rangeID], subNode.Value.IntValue);
                // test topNChildren and assert topNResults are sorted by count
                if (rangeID < topNResult.LabelValues.Length)
                {
                    LabelAndValue topNsubNode = topNResult.LabelValues[rangeID];
                    AssertEquals(expectedTopNChildrenCounts[numRange - rangeID - 1], topNsubNode.Value.IntValue);
                }

                LongRange range = ranges[rangeID];

                // Test drill-down:
                DrillDownQuery ddq = new DrillDownQuery(config);
                ddq.Add("field", Lucene.Documents.LongRange.NewIntersectsQuery("field", range.Min, range.Max));
                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandomSingleDimDoubles()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs);
        }

        double[] mins = new double[numDocs];
        double[] maxes = new double[numDocs];
        double minValue = double.PositiveInfinity;
        double maxValue = double.NegativeInfinity;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            double min = Random().NextDouble();
            double max = Random().NextDouble();
            if (min > max)
            {
                double tmp = min;
                min = max;
                max = tmp;
            }

            mins[i] = min;
            maxes[i] = max;
            doc.Add(new DoubleRangeDocValuesField("field", DoubleArray(min), DoubleArray(max)));
            doc.Add(new Lucene.Documents.DoubleRange("field", DoubleArray(min), DoubleArray(max)));
            w.AddDocument(doc);
            minValue = Math.Min(minValue, min);
            maxValue = Math.Max(maxValue, min);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r, false);
        FacetsConfig config = new FacetsConfig();

        int numIters = AtLeast(10);
        for (int iter = 0; iter < numIters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter);
            }

            int numRange = TestUtil.NextInt(Random(), 1, 100);
            DoubleRange[] ranges = new DoubleRange[numRange];
            int[] expectedCounts = new int[numRange];
            int[] expectedTopNChildrenCounts = new int[numRange];
            double minAcceptedValue = double.PositiveInfinity;
            double maxAcceptedValue = double.NegativeInfinity;
            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                double min;
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    DoubleRange prevRange = ranges[Random().NextInt(rangeID)];
                    if (Random().NextBoolean())
                    {
                        min = prevRange.Min[0];
                    }
                    else
                    {
                        min = prevRange.Max[0];
                    }
                }
                else
                {
                    min = Random().NextDouble();
                }

                double max;
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    DoubleRange prevRange = ranges[Random().NextInt(rangeID)];
                    if (Random().NextBoolean())
                    {
                        max = prevRange.Min[0];
                    }
                    else
                    {
                        max = prevRange.Max[0];
                    }
                }
                else
                {
                    max = Random().NextDouble();
                }

                if (min > max)
                {
                    double x = min;
                    min = max;
                    max = x;
                }

                bool minIncl;
                bool maxIncl;

                // NOTE: max - min >= 0 is here to handle the common overflow case!
                if (max - min >= 0 && max - min < 2)
                {
                    // If max == min or max == min+1, we always do inclusive, else we might pass an empty
                    // range and hit exc from LongRange's ctor:
                    minIncl = true;
                    maxIncl = true;
                }
                else
                {
                    minIncl = Random().NextBoolean();
                    maxIncl = Random().NextBoolean();
                }

                ranges[rangeID] = new DoubleRange("r" + rangeID, min, minIncl, max, maxIncl);
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + ": " + ranges[rangeID]);
                }

                byte[] queryPackedValue = new byte[2 * sizeof(double)];
                VerifyAndEncode(new double[] { min }, new double[] { max }, queryPackedValue);
                ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(sizeof(double));
                for (int i = 0; i < numDocs; i++)
                {
                    byte[] packedValue = new byte[2 * sizeof(double)];
                    VerifyAndEncode(new double[] { mins[i] }, new double[] { maxes[i] }, packedValue);
                    if (RangeFieldQuery.QueryType.Intersects.Matches(queryPackedValue, packedValue, 1, sizeof(double), comparator))
                    {
                        expectedCounts[rangeID]++;
                        expectedTopNChildrenCounts[rangeID]++;
                        minAcceptedValue = Math.Min(minAcceptedValue, mins[i]);
                        maxAcceptedValue = Math.Max(maxAcceptedValue, maxes[i]);
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchQuery;
            if (Random().NextBoolean())
            {
                fastMatchQuery = Lucene.Documents.DoubleRange.NewIntersectsQuery("field", new double[] { minAcceptedValue }, new double[] { maxAcceptedValue });
            }
            else
            {
                fastMatchQuery = null;
            }

            Facets facets = new DoubleRangeOnRangeFacetCounts("field", sfc, RangeFieldQuery.QueryType.Intersects, fastMatchQuery, ranges);
            FacetResult result = facets.GetAllChildren("field");
            AssertEquals(numRange, result.LabelValues.Length);
            FacetResult topNResult = facets.GetTopChildren(numRange, "field");
            Arrays.Sort(expectedTopNChildrenCounts);

            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + " expectedCount=" + expectedCounts[rangeID]);
                }

                LabelAndValue subNode = result.LabelValues[rangeID];
                AssertEquals("r" + rangeID, subNode.Label);
                AssertEquals(expectedCounts[rangeID], subNode.Value.IntValue);
                // test topNChildren and assert topNResults are sorted by count
                if (rangeID < topNResult.LabelValues.Length)
                {
                    LabelAndValue topNsubNode = topNResult.LabelValues[rangeID];
                    AssertEquals(expectedTopNChildrenCounts[numRange - rangeID - 1], topNsubNode.Value.IntValue);
                }

                DoubleRange range = ranges[rangeID];

                // Test drill-down:
                DrillDownQuery ddq = new DrillDownQuery(config);
                ddq.Add("field", Lucene.Documents.DoubleRange.NewIntersectsQuery("field", range.Min, range.Max));
                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandomMultiDimDoubles()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        int dims = Random().NextInt(2, 5);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs);
        }

        double[][] mins = new double[numDocs][];

        for (int row2 = 0; row2 < mins.Length; row2++)
        {
            mins[row2] = new double[dims];
        }

        double[][] maxes = new double[numDocs][];

        for (int row3 = 0; row3 < maxes.Length; row3++)
        {
            maxes[row3] = new double[dims];
        }

        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            for (int dim = 0; dim < dims; dim++)
            {
                double min = Random().NextDouble();
                double max = Random().NextDouble();
                if (min > max)
                {
                    double tmp = min;
                    min = max;
                    max = tmp;
                }

                mins[i][dim] = min;
                maxes[i][dim] = max;
            }

            doc.Add(new DoubleRangeDocValuesField("field", mins[i], maxes[i]));
            doc.Add(new Lucene.Documents.DoubleRange("field", mins[i], maxes[i]));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r, false);
        FacetsConfig config = new FacetsConfig();

        int numIters = AtLeast(10);
        for (int iter = 0; iter < numIters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter);
            }

            int numRange = TestUtil.NextInt(Random(), 1, 100);
            DoubleRange[] ranges = new DoubleRange[numRange];
            int[] expectedCounts = new int[numRange];
            int[] expectedTopNChildrenCounts = new int[numRange];
            double[] minAcceptedValue = new double[dims];
            Arrays.Fill(minAcceptedValue, double.PositiveInfinity);
            double[] maxAcceptedValue = new double[dims];
            Arrays.Fill(maxAcceptedValue, double.NegativeInfinity);
            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                double[] min = new double[dims];
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    DoubleRange prevRange = ranges[Random().NextInt(rangeID)];
                    for (int dim = 0; dim < dims; dim++)
                    {
                        if (Random().NextBoolean())
                        {
                            min[dim] = prevRange.Min[dim];
                        }
                        else
                        {
                            min[dim] = prevRange.Max[dim];
                        }
                    }
                }
                else
                {
                    for (int dim = 0; dim < dims; dim++)
                    {
                        min[dim] = Random().NextDouble();
                    }
                }

                double[] max = new double[dims];
                if (rangeID > 0 && Random().NextInt(10) == 7)
                {
                    // Use an existing boundary:
                    DoubleRange prevRange = ranges[Random().NextInt(rangeID)];
                    for (int dim = 0; dim < dims; dim++)
                    {
                        if (Random().NextBoolean())
                        {
                            max[dim] = prevRange.Min[dim];
                        }
                        else
                        {
                            max[dim] = prevRange.Max[dim];
                        }
                    }
                }
                else
                {
                    for (int dim = 0; dim < dims; dim++)
                    {
                        max[dim] = Random().NextDouble();
                    }
                }

                for (int dim = 0; dim < dims; dim++)
                {
                    if (min[dim] > max[dim])
                    {
                        double x = min[dim];
                        min[dim] = max[dim];
                        max[dim] = x;
                    }
                }

                ranges[rangeID] = new DoubleRange("r" + rangeID, min, max);
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + ": " + ranges[rangeID]);
                }

                byte[] queryPackedValue = new byte[2 * sizeof(double) * dims];
                ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(sizeof(double));
                VerifyAndEncode(min, max, queryPackedValue);
                for (int i = 0; i < numDocs; i++)
                {
                    byte[] packedValue = new byte[2 * sizeof(double) * dims];
                    VerifyAndEncode(mins[i], maxes[i], packedValue);
                    if (RangeFieldQuery.QueryType.Intersects.Matches(queryPackedValue, packedValue, dims, sizeof(double), comparator))
                    {
                        expectedCounts[rangeID]++;
                        expectedTopNChildrenCounts[rangeID]++;
                        for (int dim = 0; dim < dims; dim++)
                        {
                            minAcceptedValue[dim] = Math.Min(minAcceptedValue[dim], mins[i][dim]);
                            maxAcceptedValue[dim] = Math.Max(maxAcceptedValue[dim], maxes[i][dim]);
                        }
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchQuery;
            if (Random().NextBoolean())
            {
                fastMatchQuery = Lucene.Documents.DoubleRange.NewIntersectsQuery("field", minAcceptedValue, maxAcceptedValue);
            }
            else
            {
                fastMatchQuery = null;
            }

            Facets facets = new DoubleRangeOnRangeFacetCounts("field", sfc, RangeFieldQuery.QueryType.Intersects, fastMatchQuery, ranges);
            FacetResult result = facets.GetAllChildren("field");
            AssertEquals(numRange, result.LabelValues.Length);
            FacetResult topNResult = facets.GetTopChildren(numRange, "field");
            Arrays.Sort(expectedTopNChildrenCounts);

            for (int rangeID = 0; rangeID < numRange; rangeID++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  range " + rangeID + " expectedCount=" + expectedCounts[rangeID]);
                }

                LabelAndValue subNode = result.LabelValues[rangeID];
                AssertEquals("r" + rangeID, subNode.Label);
                AssertEquals(expectedCounts[rangeID], subNode.Value.IntValue);
                // test topNChildren and assert topNResults are sorted by count
                if (rangeID < topNResult.LabelValues.Length)
                {
                    LabelAndValue topNsubNode = topNResult.LabelValues[rangeID];
                    AssertEquals(expectedTopNChildrenCounts[numRange - rangeID - 1], topNsubNode.Value.IntValue);
                }

                DoubleRange range = ranges[rangeID];

                // Test drill-down:
                DrillDownQuery ddq = new DrillDownQuery(config);
                ddq.Add("field", Lucene.Documents.DoubleRange.NewIntersectsQuery("field", range.Min, range.Max));
                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestMissingValues()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        LongRangeDocValuesField field = new LongRangeDocValuesField("field", LongArray(0L), LongArray(10L));
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            if (l % 5 == 0)
            {
                // Every 5th doc is missing the value:
                w.AddDocument(new Document());
                continue;
            }

            SetLongRangeValue(field, l, l + 10L);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets facets = new LongRangeOnRangeFacetCounts("field", fc, RangeFieldQuery.QueryType.Intersects, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, false));

        AssertEquals("dim=field path=[] value=24 childCount=5\n  less than 10 (8)\n  less than or equal to 10 (8)\n  over 90 (16)\n  90 or above (16)\n  over 1000 (0)\n", facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=24 childCount=4\n  90 or above (16)\n  over 90 (16)\n  less than 10 (8)\n  less than or equal to 10 (8)\n", facets.GetTopChildren(4, "field").ToString());

        w.Dispose();
        IOUtils.Dispose(r, d);
    }

    public virtual void TestLongRangeEquals()
    {
        AssertEquals(new LongRange("field", -7, true, 17, false), new LongRange("field", -7, true, 17, false));
        AssertEquals(new LongRange("field", -7, true, 17, false).GetHashCode(), new LongRange("field", -7, true, 17, false).GetHashCode());
        AssertNotEquals(new LongRange("field", -7, true, 17, false), new LongRange("field", -7, true, 17, true));
        AssertNotEquals(new LongRange("field", -7, true, 17, false).GetHashCode(), new LongRange("field", -7, true, 17, true).GetHashCode());
        AssertNotEquals(new LongRange("field", -7, true, 17, false), new LongRange("field", -7, true, 18, false));
        AssertNotEquals(new LongRange("field", -7, true, 17, false).GetHashCode(), new LongRange("field", -7, true, 18, false).GetHashCode());
        // mutlidim tests
        AssertEquals(new LongRange("field", LongArray(-7, -8), LongArray(17, 18)), new LongRange("field", LongArray(-7, -8), LongArray(17, 18)));
        AssertEquals(new LongRange("field", LongArray(-7, -8), LongArray(17, 18)).GetHashCode(), new LongRange("field", LongArray(-7, -8), LongArray(17, 18)).GetHashCode());
        AssertNotEquals(new LongRange("field", LongArray(-7, -8, -9), LongArray(17, 18, 19)).GetHashCode(), new LongRange("field", LongArray(-7, -8), LongArray(17, 18)).GetHashCode());
        AssertNotEquals(new LongRange("field", LongArray(-7, -9), LongArray(17, 18)).GetHashCode(), new LongRange("field", LongArray(-7, -8), LongArray(17, 18)).GetHashCode());
        AssertNotEquals(new LongRange("field", LongArray(-7, -8), LongArray(17, 19)).GetHashCode(), new LongRange("field", LongArray(-7, -8), LongArray(17, 18)).GetHashCode());
    }

    public virtual void TestDoubleRangeEquals()
    {
        AssertEquals(new DoubleRange("field", -7D, true, 17D, false), new DoubleRange("field", -7D, true, 17D, false));
        AssertEquals(new DoubleRange("field", -7D, true, 17D, false).GetHashCode(), new DoubleRange("field", -7D, true, 17D, false).GetHashCode());
        AssertNotEquals(new DoubleRange("field", -7D, true, 17D, false), new DoubleRange("field", -7D, true, 17D, true));
        AssertNotEquals(new DoubleRange("field", -7D, true, 17D, false).GetHashCode(), new DoubleRange("field", -7D, true, 17D, true).GetHashCode());
        AssertNotEquals(new DoubleRange("field", -7D, true, 17D, false), new DoubleRange("field", -7D, true, 18D, false));
        AssertNotEquals(new DoubleRange("field", -7D, true, 17D, false).GetHashCode(), new DoubleRange("field", -7D, true, 18, false).GetHashCode());
        // multidim tests
        AssertEquals(new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)), new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)));
        AssertEquals(new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)).GetHashCode(), new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)).GetHashCode());
        AssertNotEquals(new DoubleRange("field", DoubleArray(-7D, -8D, -9D), DoubleArray(17D, 18D, 19D)), new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)));
        AssertNotEquals(new DoubleRange("field", DoubleArray(-7D, -9D), DoubleArray(17D, 18D)), new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)));
        AssertNotEquals(new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 19D)), new DoubleRange("field", DoubleArray(-7D, -8D), DoubleArray(17D, 18D)));
    }

    private void SetLongRangeValue(LongRangeDocValuesField field, long min, long max)
    {
        SetLongRangeValue(field, LongArray(min), LongArray(max));
    }

    private void SetLongRangeValue(LongRangeDocValuesField field, long[] min, long[] max)
    {
        byte[] encodedValue = new byte[2 * min.Length * sizeof(long)];
        Lucene.Documents.LongRange.VerifyAndEncode(min, max, encodedValue);
        field.SetBytesValue(new BytesRef(encodedValue));
    }

    private void SetDoubleRangeValue(DoubleRangeDocValuesField field, double min, double max)
    {
        SetDoubleRangeValue(field, DoubleArray(min), DoubleArray(max));
    }

    private void SetDoubleRangeValue(DoubleRangeDocValuesField field, double[] min, double[] max)
    {
        byte[] encodedValue = new byte[2 * min.Length * sizeof(double)];
        Lucene.Documents.DoubleRange.VerifyAndEncode(min, max, encodedValue);
        field.SetBytesValue(new BytesRef(encodedValue));
    }

    private static long[] LongArray(params long[] longs)
    {
        long[] ret = new long[longs.Length];
        Array.Copy(longs, 0, ret, 0, longs.Length);
        return ret;
    }

    private static double[] DoubleArray(params double[] doubles)
    {
        double[] ret = new double[doubles.Length];
        Array.Copy(doubles, 0, ret, 0, doubles.Length);
        return ret;
    }
}
