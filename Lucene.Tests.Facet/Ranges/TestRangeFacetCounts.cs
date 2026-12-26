using Lucene.Documents;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using DrillSidewaysResult = Lucene.Facet.DrillSideways.DrillSidewaysResult;

namespace Lucene.Facet.Ranges;

public class TestRangeFacetCounts : FacetTestCase
{
    public virtual void TestOverlappingRangeTreeBoundaries()
    {
        LongRange[] ranges = new LongRange[64];
        ranges[0] = new LongRange("all", long.MinValue, true, long.MaxValue, true);
        ranges[1] = new LongRange("min", long.MinValue, true, long.MinValue, true);
        ranges[2] = new LongRange("max", long.MaxValue, true, long.MaxValue, true);
        for (int i = 3; i < ranges.Length; i++)
        {
            long start = Random().NextInt(512) - 256;
            ranges[i] = new LongRange("range" + i, start, true, start + Random().NextInt(12), true);
        }

        int[] counts = new int[ranges.Length];
        int[] expected = new int[ranges.Length];
        LongRangeCounter counter = LongRangeCounter.Create(ranges, counts);
        foreach (LongRange range in ranges)
        {
            foreach (long value in new long[] { range.Min, range.Max })
            {
                counter.AddSingleValued(value);
                for (int i = 0; i < ranges.Length; i++)
                {
                    if (ranges[i].Accept(value))
                    {
                        expected[i]++;
                    }
                }
            }
        }

        AssertEquals(0, counter.Finish());
        AssertArrayEquals(expected, counts);
    }

    public virtual void TestBasicLong()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        NumericDocValuesField field = new NumericDocValuesField("field", 0L);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            field.SetLongValue(l);
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        field.SetLongValue(long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, true));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=22 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (9)\n  90 or above (10)\n  over 1000 (1)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=22 childCount=5\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", result.ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestBasicLongMultiValued()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        // just index the same value twice each time and make sure we don't double count
        SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("field", 0L);
        SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("field", 0L);
        doc.Add(field1);
        doc.Add(field2);
        for (long l = 0; l < 100; l++)
        {
            field1.SetLongValue(l);
            field2.SetLongValue(l);
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        field1.SetLongValue(long.MaxValue);
        field2.SetLongValue(long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, true));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=22 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (9)\n  90 or above (10)\n  over 1000 (1)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=22 childCount=5\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", result.ToString());

        // test getTopChildren(0, dim)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(0, "field"));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestBasicLongMultiValuedMixedSegmentTypes()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("field", 0L);
        SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("field", 0L);
        // write docs as two segments (50 in each). the first segment will contain a mix of single- and
        // multi-value cases, while the second segment will be all single values.
        for (int l = 0; l < 100; l++)
        {
            field1.SetLongValue(l);
            field2.SetLongValue(l);
            Document doc = new Document();
            doc.Add(field1);
            if (l == 0)
            {
                doc.Add(field2);
            }
            else if (l < 50)
            {
                if (Random().NextBoolean())
                {
                    doc.Add(field2);
                }
            }

            w.AddDocument(doc);
            if (l == 50)
            {
                w.Commit();
            }
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, true));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=21 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (9)\n  90 or above (10)\n  over 1000 (0)\n", result.ToString());

        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=21 childCount=4\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestLongGetAllDims()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        NumericDocValuesField field = new NumericDocValuesField("field", 0L);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            field.SetLongValue(l);
            w.AddDocument(doc);
        }

        // Also add Long.MAX_VALUE
        field.SetLongValue(long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, true));

        IList<FacetResult> result = facets.GetAllDims(10);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=22 childCount=5\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n  over 1000 (1)\n", result[0].ToString());

        // test getAllDims(1)
        result = facets.GetAllDims(1);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=22 childCount=5\n  less than or equal to 10 (11)\n", result[0].ToString());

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

    public virtual void TestUselessRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LongRange("useless", 7, true, 6, true));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new LongRange("useless", 7, true, 7, false));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new DoubleRange("useless", 7.0, true, 6.0, true));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new DoubleRange("useless", 7.0, true, 7.0, false));
    }

    public virtual void TestLongMinMax()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        NumericDocValuesField field = new NumericDocValuesField("field", 0L);
        doc.Add(field);
        field.SetLongValue(long.MinValue);
        w.AddDocument(doc);
        field.SetLongValue(0);
        w.AddDocument(doc);
        field.SetLongValue(long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("min", long.MinValue, true, long.MinValue, true), new LongRange("max", long.MaxValue, true, long.MaxValue, true), new LongRange("all0", long.MinValue, true, long.MaxValue, true), new LongRange("all1", long.MinValue, false, long.MaxValue, true), new LongRange("all2", long.MinValue, true, long.MaxValue, false), new LongRange("all3", long.MinValue, false, long.MaxValue, false));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=3 childCount=6\n  min (1)\n  max (1)\n  all0 (3)\n  all1 (2)\n  all2 (2)\n  all3 (1)\n", result.ToString());

        result = facets.GetTopChildren(5, "field");
        AssertEquals("dim=field path=[] value=3 childCount=6\n  all0 (3)\n  all1 (2)\n  all2 (2)\n  all3 (1)\n  max (1)\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestOverlappedEndStart()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        NumericDocValuesField field = new NumericDocValuesField("field", 0L);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            field.SetLongValue(l);
            w.AddDocument(doc);
        }

        field.SetLongValue(long.MaxValue);
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("0-10", 0L, true, 10L, true), new LongRange("10-20", 10L, true, 20L, true), new LongRange("20-30", 20L, true, 30L, true), new LongRange("30-40", 30L, true, 40L, true));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=41 childCount=4\n  0-10 (11)\n  10-20 (11)\n  20-30 (11)\n  30-40 (11)\n", result.ToString());

        result = facets.GetTopChildren(3, "field");
        AssertEquals("dim=field path=[] value=41 childCount=4\n  0-10 (11)\n  10-20 (11)\n  20-30 (11)\n", result.ToString());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestEmptyRangesSingleValued()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        NumericDocValuesField field = new NumericDocValuesField("field", 0L);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            field.SetLongValue(l);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc);

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=0 childCount=0\n", result.ToString());
        result = facets.GetTopChildren(1, "field");
        AssertEquals("dim=field path=[] value=0 childCount=0\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestEmptyRangesMultiValued()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("field", 0L);
        SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("field", 0L);
        doc.Add(field1);
        doc.Add(field2);
        for (long l = 0; l < 100; l++)
        {
            field1.SetLongValue(l);
            field2.SetLongValue(l);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongRangeFacetCounts("field", fc);

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=0 childCount=0\n", result.ToString());
        result = facets.GetTopChildren(1, "field");
        AssertEquals("dim=field path=[] value=0 childCount=0\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    /// <summary>
    /// Tests single request that mixes Range and non-Range faceting, with DrillSideways and taxonomy.
    /// </summary>
    public virtual void TestMixedRangeAndNonRangeTaxonomy()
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
            doc.Add(new NumericDocValuesField("field", l));
            // For drill down by numeric range:
            doc.Add(new LongPoint("field", l));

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
        DrillSidewaysResult dsr = ds.Search(null, ddq, 10);

        AssertEquals(100, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=100 childCount=2\n  b (75)\n  a (25)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=21 childCount=4\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", dsr.Facets.GetTopChildren(10, "field").ToString());

        // Second search, drill down on dim=b:
        ddq = new DrillDownQuery(config);
        ddq.Add("dim", "b");
        dsr = ds.Search(null, ddq, 10);

        AssertEquals(75, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=100 childCount=2\n  b (75)\n  a (25)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=16 childCount=4\n  90 or above (8)\n  less than or equal to 10 (8)\n  less than 10 (7)\n  over 90 (7)\n", dsr.Facets.GetTopChildren(10, "field").ToString());

        // Third search, drill down on "less than or equal to 10":
        ddq = new DrillDownQuery(config);
        ddq.Add("field", LongPoint.NewRangeQuery("field", 0L, 10L));
        dsr = ds.Search(null, ddq, 10);

        AssertEquals(11, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=dim path=[] value=11 childCount=2\n  b (8)\n  a (3)\n", dsr.Facets.GetTopChildren(10, "dim").ToString());
        AssertEquals("dim=field path=[] value=21 childCount=4\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", dsr.Facets.GetTopChildren(10, "field").ToString());
        w.Dispose();
        IOUtils.Dispose(tw, tr, td, r, d);
    }

    private sealed class AnonymousDrillSideways(TestRangeFacetCounts pclass, FacetsConfig config, IndexSearcher s, TaxonomyReader tr) : DrillSideways(s, config, tr)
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
            byDim.Put("field", new LongRangeFacetCounts("field", fieldFC, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, false)));
            byDim.Put("dim", pclass.GetTaxonomyFacetCounts(taxoReader, config, dimFC));
            return new MultiFacets(byDim, null);
        }

        protected override bool ScoreSubDocsAtOnce()
        {
            return Random().NextBoolean();
        }
    }

    public virtual void TestBasicDouble()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        DoubleDocValuesField field = new DoubleDocValuesField("field", 0.0);
        doc.Add(field);
        for (int i = 0; i < 100; i++)
        {
            field.SetDoubleValue(i);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets facets = new DoubleRangeFacetCounts("field", fc, new DoubleRange("less than 10", 0.0, true, 10.0, false), new DoubleRange("less than or equal to 10", 0.0, true, 10.0, true), new DoubleRange("over 90", 90.0, false, 100.0, false), new DoubleRange("90 or above", 90.0, true, 100.0, false), new DoubleRange("over 1000", 1000.0, false, double.PositiveInfinity, false));

        AssertEquals("dim=field path=[] value=21 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (9)\n  90 or above (10)\n  over 1000 (0)\n", facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=21 childCount=4\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", facets.GetTopChildren(4, "field").ToString());
        w.Dispose();
        IOUtils.Dispose(r, d);
    }

    public virtual void TestBasicDoubleMultiValued()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        // index the same value twice and make sure we don't double count
        SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("field", 0);
        SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("field", 0);
        doc.Add(field1);
        doc.Add(field2);
        for (int i = 0; i < 100; i++)
        {
            field1.SetLongValue(NumericUtils.DoubleToSortableLong(i));
            field2.SetLongValue(NumericUtils.DoubleToSortableLong(i));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets facets = new DoubleRangeFacetCounts("field", fc, new DoubleRange("less than 10", 0.0, true, 10.0, false), new DoubleRange("less than or equal to 10", 0.0, true, 10.0, true), new DoubleRange("over 90", 90.0, false, 100.0, false), new DoubleRange("90 or above", 90.0, true, 100.0, false), new DoubleRange("over 1000", 1000.0, false, double.PositiveInfinity, false));

        facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=21 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (9)\n  90 or above (10)\n  over 1000 (0)\n", facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=21 childCount=4\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", facets.GetTopChildren(4, "field").ToString());
        facets.GetTopChildren(4, "field");
        w.Dispose();
        IOUtils.Dispose(r, d);
    }

    public virtual void TestBasicDoubleMultiValuedMixedSegmentTypes()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("field", 0L);
        SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("field", 0L);
        // write docs as two segments (50 in each). the first segment will contain a mix of single- and
        // multi-value cases, while the second segment will be all single values.
        for (int l = 0; l < 100; l++)
        {
            field1.SetLongValue(NumericUtils.DoubleToSortableLong(l));
            field2.SetLongValue(NumericUtils.DoubleToSortableLong(l));
            Document doc = new Document();
            doc.Add(field1);
            if (l == 0)
            {
                doc.Add(field2);
            }
            else if (l < 50)
            {
                if (Random().NextBoolean())
                {
                    doc.Add(field2);
                }
            }

            w.AddDocument(doc);
            if (l == 50)
            {
                w.Commit();
            }
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new DoubleRangeFacetCounts("field", fc, new DoubleRange("less than 10", 0.0, true, 10.0, false), new DoubleRange("less than or equal to 10", 0.0, true, 10.0, true), new DoubleRange("over 90", 90.0, false, 100.0, false), new DoubleRange("90 or above", 90.0, true, 100.0, false), new DoubleRange("over 1000", 1000.0, false, double.PositiveInfinity, false));

        FacetResult result = facets.GetAllChildren("field");
        AssertEquals("dim=field path=[] value=21 childCount=5\n  less than 10 (10)\n  less than or equal to 10 (11)\n  over 90 (9)\n  90 or above (10)\n  over 1000 (0)\n", result.ToString());
        result = facets.GetTopChildren(4, "field");
        AssertEquals("dim=field path=[] value=21 childCount=4\n  less than or equal to 10 (11)\n  90 or above (10)\n  less than 10 (10)\n  over 90 (9)\n", result.ToString());

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestRandomLongsSingleValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs);
        }

        long[] values = new long[numDocs];
        long minValue = long.MaxValue;
        long maxValue = long.MinValue;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            long v = Random().NextLong();
            values[i] = v;
            doc.Add(new NumericDocValuesField("field", v));
            doc.Add(new LongPoint("field", v));
            w.AddDocument(doc);
            minValue = Math.Min(minValue, v);
            maxValue = Math.Max(maxValue, v);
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
                        min = prevRange.Min;
                    }
                    else
                    {
                        min = prevRange.Max;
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
                        max = prevRange.Min;
                    }
                    else
                    {
                        max = prevRange.Max;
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

                // Do "slow but hopefully correct" computation of
                // expected count:
                for (int i = 0; i < numDocs; i++)
                {
                    bool accept = true;
                    if (minIncl)
                    {
                        accept &= values[i] >= min;
                    }
                    else
                    {
                        accept &= values[i] > min;
                    }

                    if (maxIncl)
                    {
                        accept &= values[i] <= max;
                    }
                    else
                    {
                        accept &= values[i] < max;
                    }

                    if (accept)
                    {
                        expectedCounts[rangeID]++;
                        expectedTopNChildrenCounts[rangeID]++;
                        minAcceptedValue = Math.Min(minAcceptedValue, values[i]);
                        maxAcceptedValue = Math.Max(maxAcceptedValue, values[i]);
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchQuery;
            if (Random().NextBoolean())
            {
                if (Random().NextBoolean())
                {
                    fastMatchQuery = LongPoint.NewRangeQuery("field", minValue, maxValue);
                }
                else
                {
                    fastMatchQuery = LongPoint.NewRangeQuery("field", minAcceptedValue, maxAcceptedValue);
                }
            }
            else
            {
                fastMatchQuery = null;
            }

            if (Random().NextBoolean())
            {
                LongValuesSource vs = LongValuesSource.FromLongField("field");
                MultiLongValuesSource mvs = MultiLongValuesSource.FromLongField("field");
                Facets facets;
                if (Random().NextBoolean())
                {
                    facets = new LongRangeFacetCounts("field", vs, sfc, fastMatchQuery, ranges);
                }
                else if (Random().NextBoolean())
                {
                    facets = new LongRangeFacetCounts("field", mvs, sfc, fastMatchQuery, ranges);
                }
                else
                {
                    facets = new LongRangeFacetCounts("field", MultiLongValuesSource.FromSingleValued(vs), sfc, fastMatchQuery, ranges);
                }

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
                    if (Random().NextBoolean())
                    {
                        ddq.Add("field", LongPoint.NewRangeQuery("field", range.Min, range.Max));
                    }
                    else if (Random().NextBoolean())
                    {
                        ddq.Add("field", range.GetQuery(fastMatchQuery, mvs));
                    }
                    else
                    {
                        ddq.Add("field", range.GetQuery(fastMatchQuery, vs));
                    }

                    AssertEquals(expectedCounts[rangeID], s.Count(ddq));
                }
            }
            else
            {
                MultiLongValuesSource vs = MultiLongValuesSource.FromLongField("field");
                Facets facets = new LongRangeFacetCounts("field", vs, sfc, fastMatchQuery, ranges);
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
                    if (Random().NextBoolean())
                    {
                        ddq.Add("field", LongPoint.NewRangeQuery("field", range.Min, range.Max));
                    }
                    else
                    {
                        ddq.Add("field", range.GetQuery(fastMatchQuery, vs));
                    }

                    AssertEquals(expectedCounts[rangeID], s.Count(ddq));
                }
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandomLongsMultiValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs);
        }

        long[][] values = new long[numDocs][];
        long minValue = long.MaxValue;
        long maxValue = long.MinValue;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            int numVals = RandomNumbers.RandomIntBetween(Random(), 1, 50);
            if (Random().NextInt(10) == 0)
            {
                numVals = 1; // make sure we have ample testing of single-value cases
            }

            values[i] = new long[numVals];
            for (int j = 0; j < numVals; j++)
            {
                long v = Random().NextLong();
                values[i][j] = v;
                doc.Add(new SortedNumericDocValuesField("field", v));
                doc.Add(new LongPoint("field", v));
                minValue = Math.Min(minValue, v);
                maxValue = Math.Max(maxValue, v);
            }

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
                        min = prevRange.Min;
                    }
                    else
                    {
                        min = prevRange.Max;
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
                        max = prevRange.Min;
                    }
                    else
                    {
                        max = prevRange.Max;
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

                // Do "slow but hopefully correct" computation of
                // expected count:
                for (int i = 0; i < numDocs; i++)
                {
                    for (int j = 0; j < values[i].Length; j++)
                    {
                        bool accept = true;
                        if (minIncl)
                        {
                            accept &= values[i][j] >= min;
                        }
                        else
                        {
                            accept &= values[i][j] > min;
                        }

                        if (maxIncl)
                        {
                            accept &= values[i][j] <= max;
                        }
                        else
                        {
                            accept &= values[i][j] < max;
                        }

                        if (accept)
                        {
                            expectedCounts[rangeID]++;
                            expectedTopNChildrenCounts[rangeID]++;
                            minAcceptedValue = Math.Min(minAcceptedValue, values[i][j]);
                            maxAcceptedValue = Math.Max(maxAcceptedValue, values[i][j]);
                            break; // ensure each doc can contribute at most 1 count to each range
                        }
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchQuery;
            if (Random().NextBoolean())
            {
                if (Random().NextBoolean())
                {
                    fastMatchQuery = LongPoint.NewRangeQuery("field", minValue, maxValue);
                }
                else
                {
                    fastMatchQuery = LongPoint.NewRangeQuery("field", minAcceptedValue, maxAcceptedValue);
                }
            }
            else
            {
                fastMatchQuery = null;
            }

            Facets facets;
            if (Random().NextBoolean())
            {
                facets = new LongRangeFacetCounts("field", MultiLongValuesSource.FromLongField("field"), sfc, fastMatchQuery, ranges);
            }
            else
            {
                facets = new LongRangeFacetCounts("field", (MultiLongValuesSource)null, sfc, fastMatchQuery, ranges);
            }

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
                if (Random().NextBoolean())
                {
                    ddq.Add("field", LongPoint.NewRangeQuery("field", range.Min, range.Max));
                }
                else
                {
                    ddq.Add("field", SortedNumericDocValuesField.NewSlowRangeQuery("field", range.Min, range.Max));
                }

                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandomDoublesSingleValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        double[] values = new double[numDocs];
        double minValue = double.PositiveInfinity;
        double maxValue = double.NegativeInfinity;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            double v = Random().NextDouble();
            values[i] = v;
            doc.Add(new DoubleDocValuesField("field", v));
            doc.Add(new DoublePoint("field", v));
            w.AddDocument(doc);
            minValue = Math.Min(minValue, v);
            maxValue = Math.Max(maxValue, v);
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

            int numRange = TestUtil.NextInt(Random(), 1, 5);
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
                        min = prevRange.Min;
                    }
                    else
                    {
                        min = prevRange.Max;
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
                        max = prevRange.Min;
                    }
                    else
                    {
                        max = prevRange.Max;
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

                long minAsLong = NumericUtils.DoubleToSortableLong(min);
                long maxAsLong = NumericUtils.DoubleToSortableLong(max);
                // NOTE: maxAsLong - minAsLong >= 0 is here to handle the common overflow case!
                if (maxAsLong - minAsLong >= 0 && maxAsLong - minAsLong < 2)
                {
                    minIncl = true;
                    maxIncl = true;
                }
                else
                {
                    minIncl = Random().NextBoolean();
                    maxIncl = Random().NextBoolean();
                }

                ranges[rangeID] = new DoubleRange("r" + rangeID, min, minIncl, max, maxIncl);

                // Do "slow but hopefully correct" computation of
                // expected count:
                for (int i = 0; i < numDocs; i++)
                {
                    bool accept = true;
                    if (minIncl)
                    {
                        accept &= values[i] >= min;
                    }
                    else
                    {
                        accept &= values[i] > min;
                    }

                    if (maxIncl)
                    {
                        accept &= values[i] <= max;
                    }
                    else
                    {
                        accept &= values[i] < max;
                    }

                    if (accept)
                    {
                        expectedCounts[rangeID]++;
                        expectedTopNChildrenCounts[rangeID]++;
                        minAcceptedValue = Math.Min(minAcceptedValue, values[i]);
                        maxAcceptedValue = Math.Max(maxAcceptedValue, values[i]);
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchFilter;
            if (Random().NextBoolean())
            {
                if (Random().NextBoolean())
                {
                    fastMatchFilter = DoublePoint.NewRangeQuery("field", minValue, maxValue);
                }
                else
                {
                    fastMatchFilter = DoublePoint.NewRangeQuery("field", minAcceptedValue, maxAcceptedValue);
                }
            }
            else
            {
                fastMatchFilter = null;
            }

            DoubleValuesSource vs = DoubleValuesSource.FromDoubleField("field");
            MultiDoubleValuesSource mvs = MultiDoubleValuesSource.FromDoubleField("field");
            Facets facets;
            if (Random().NextBoolean())
            {
                facets = new DoubleRangeFacetCounts("field", vs, sfc, fastMatchFilter, ranges);
            }
            else if (Random().NextBoolean())
            {
                facets = new DoubleRangeFacetCounts("field", MultiDoubleValuesSource.FromSingleValued(vs), sfc, fastMatchFilter, ranges);
            }
            else
            {
                facets = new DoubleRangeFacetCounts("field", mvs, sfc, fastMatchFilter, ranges);
            }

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
                if (Random().NextBoolean())
                {
                    ddq.Add("field", DoublePoint.NewRangeQuery("field", range.Min, range.Max));
                }
                else if (Random().NextBoolean())
                {
                    ddq.Add("field", range.GetQuery(fastMatchFilter, vs));
                }
                else
                {
                    ddq.Add("field", range.GetQuery(fastMatchFilter, mvs));
                }

                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    public virtual void TestRandomDoublesMultiValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int numDocs = AtLeast(1000);
        double[][] values = new double[numDocs][];
        double minValue = double.PositiveInfinity;
        double maxValue = double.NegativeInfinity;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            int numVals = RandomNumbers.RandomIntBetween(Random(), 1, 50);
            if (Random().NextInt(10) == 0)
            {
                numVals = 1; // make sure we have ample testing of single-value cases
            }

            values[i] = new double[numVals];
            for (int j = 0; j < numVals; j++)
            {
                double v = Random().NextDouble();
                values[i][j] = v;
                doc.Add(new SortedNumericDocValuesField("field", BitConverter.DoubleToInt64Bits(v)));
                doc.Add(new DoublePoint("field", v));
                minValue = Math.Min(minValue, v);
                maxValue = Math.Max(maxValue, v);
            }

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

            int numRange = TestUtil.NextInt(Random(), 1, 5);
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
                        min = prevRange.Min;
                    }
                    else
                    {
                        min = prevRange.Max;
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
                        max = prevRange.Min;
                    }
                    else
                    {
                        max = prevRange.Max;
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

                long minAsLong = NumericUtils.DoubleToSortableLong(min);
                long maxAsLong = NumericUtils.DoubleToSortableLong(max);
                // NOTE: maxAsLong - minAsLong >= 0 is here to handle the common overflow case!
                if (maxAsLong - minAsLong >= 0 && maxAsLong - minAsLong < 2)
                {
                    minIncl = true;
                    maxIncl = true;
                }
                else
                {
                    minIncl = Random().NextBoolean();
                    maxIncl = Random().NextBoolean();
                }

                ranges[rangeID] = new DoubleRange("r" + rangeID, min, minIncl, max, maxIncl);

                // Do "slow but hopefully correct" computation of
                // expected count:
                for (int i = 0; i < numDocs; i++)
                {
                    for (int j = 0; j < values[i].Length; j++)
                    {
                        bool accept = true;
                        if (minIncl)
                        {
                            accept &= values[i][j] >= min;
                        }
                        else
                        {
                            accept &= values[i][j] > min;
                        }

                        if (maxIncl)
                        {
                            accept &= values[i][j] <= max;
                        }
                        else
                        {
                            accept &= values[i][j] < max;
                        }

                        if (accept)
                        {
                            expectedCounts[rangeID]++;
                            expectedTopNChildrenCounts[rangeID]++;
                            minAcceptedValue = Math.Min(minAcceptedValue, values[i][j]);
                            maxAcceptedValue = Math.Max(maxAcceptedValue, values[i][j]);
                            break; // ensure each doc can contribute at most 1 count to each range
                        }
                    }
                }
            }

            FacetsCollector sfc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
            Query fastMatchFilter;
            if (Random().NextBoolean())
            {
                if (Random().NextBoolean())
                {
                    fastMatchFilter = DoublePoint.NewRangeQuery("field", minValue, maxValue);
                }
                else
                {
                    fastMatchFilter = DoublePoint.NewRangeQuery("field", minAcceptedValue, maxAcceptedValue);
                }
            }
            else
            {
                fastMatchFilter = null;
            }

            Facets facets;
            if (Random().NextBoolean())
            {
                facets = new DoubleRangeFacetCounts("field", MultiDoubleValuesSource.FromDoubleField("field"), sfc, fastMatchFilter, ranges);
            }
            else
            {
                facets = new DoubleRangeFacetCounts("field", (MultiDoubleValuesSource)null, sfc, fastMatchFilter, ranges);
            }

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
                if (Random().NextBoolean())
                {
                    ddq.Add("field", DoublePoint.NewRangeQuery("field", range.Min, range.Max));
                }
                else
                {
                    ddq.Add("field", SortedNumericDocValuesField.NewSlowRangeQuery("field", BitConverter.DoubleToInt64Bits(range.Min), BitConverter.DoubleToInt64Bits(range.Max)));
                }

                AssertEquals(expectedCounts[rangeID], s.Count(ddq));
            }
        }

        w.Dispose();
        IOUtils.Dispose(r, dir);
    }

    // LUCENE-5178
    public virtual void TestMissingValues()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        NumericDocValuesField field = new NumericDocValuesField("field", 0L);
        doc.Add(field);
        for (long l = 0; l < 100; l++)
        {
            if (l % 5 == 0)
            {
                // Every 5th doc is missing the value:
                w.AddDocument(new Document());
                continue;
            }

            field.SetLongValue(l);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, false));

        AssertEquals("dim=field path=[] value=16 childCount=5\n  less than 10 (8)\n  less than or equal to 10 (8)\n  over 90 (8)\n  90 or above (8)\n  over 1000 (0)\n", facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=16 childCount=4\n  90 or above (8)\n  less than 10 (8)\n  less than or equal to 10 (8)\n  over 90 (8)\n", facets.GetTopChildren(4, "field").ToString());

        w.Dispose();
        IOUtils.Dispose(r, d);
    }

    public virtual void TestMissingValuesMultiValued()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Document doc = new Document();
        // index the same field twice to test multi-valued logic
        SortedNumericDocValuesField field1 = new SortedNumericDocValuesField("field", 0L);
        SortedNumericDocValuesField field2 = new SortedNumericDocValuesField("field", 0L);
        doc.Add(field1);
        doc.Add(field2);
        for (long l = 0; l < 100; l++)
        {
            if (l % 5 == 0)
            {
                // Every 5th doc is missing the value:
                w.AddDocument(new Document());
                continue;
            }

            field1.SetLongValue(l);
            field2.SetLongValue(l);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        Facets facets = new LongRangeFacetCounts("field", fc, new LongRange("less than 10", 0L, true, 10L, false), new LongRange("less than or equal to 10", 0L, true, 10L, true), new LongRange("over 90", 90L, false, 100L, false), new LongRange("90 or above", 90L, true, 100L, false), new LongRange("over 1000", 1000L, false, long.MaxValue, false));

        AssertEquals("dim=field path=[] value=16 childCount=5\n  less than 10 (8)\n  less than or equal to 10 (8)\n  over 90 (8)\n  90 or above (8)\n  over 1000 (0)\n", facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=16 childCount=4\n  90 or above (8)\n  less than 10 (8)\n  less than or equal to 10 (8)\n  over 90 (8)\n", facets.GetTopChildren(4, "field").ToString());

        w.Dispose();
        IOUtils.Dispose(r, d);
    }

    private class UsedQuery : Query
    {
        private readonly AtomicBoolean used;
        private readonly Query @in;

        internal UsedQuery(Query @in, AtomicBoolean used)
        {
            this.@in = @in;
            this.used = used;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && @in.Equals(((UsedQuery)other).@in);
        }

        public override int GetHashCode()
        {
            return ClassHash + @in.GetHashCode();
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query inRewritten = @in.Rewrite(indexSearcher);
            if (@in != inRewritten)
            {
                return new UsedQuery(inRewritten, used);
            }

            return base.Rewrite(indexSearcher);
        }

        public override void Visit(QueryVisitor visitor)
        {
            @in.Visit(visitor);
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight @in = this.@in.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight(this, @in);
        }

        private sealed class AnonymousFilterWeight(UsedQuery pclass, Weight @in) : FilterWeight(@in)
        {
            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                var scorer = @in.GetScorer(context);
                if (scorer == null)
                    return null;
                return new AnonymousScorerSupplier(pclass, scorer);
            }

            private sealed class AnonymousScorerSupplier(UsedQuery pclass, Scorer scorer) : ScorerSupplier
            {
                public override Scorer Get(long leadCost)
                {
                    pclass.used.Set(true);
                    return scorer;
                }

                public override long Cost => scorer.GetIterator().Cost;
            }
        }

        public override string ToString(string field)
        {
            return "UsedQuery(" + @in + ")";
        }
    }

    private class PlusOneValuesSource : DoubleValuesSource
    {
        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new AnonymousDoubleValues();
        }

        private sealed class AnonymousDoubleValues() : DoubleValues
        {
            internal int doc = -1;

            public override double DoubleValue()
            {
                return doc + 1;
            }

            public override bool AdvanceExact(int doc)
            {
                this.doc = doc;
                return true;
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            return Explanation.Match(docId + 1, "");
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override bool Equals(object obj)
        {
            return obj.GetType() == typeof(PlusOneValuesSource);
        }

        public override string ToString()
        {
            return null;
        }
    }

    public virtual void TestCustomDoubleValuesSource()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        writer.AddDocument(doc);
        writer.AddDocument(doc);
        writer.AddDocument(doc);

        // Test wants 3 docs in one segment:
        writer.ForceMerge(1);
        DoubleValuesSource vs = new PlusOneValuesSource();

        FacetsConfig config = new FacetsConfig();

        IndexReader r = writer.GetReader();

        IndexSearcher s = NewSearcher(r, false, false, Concurrency.InterSegment);
        // DrillSideways requires the entire range of docs to be scored at once, so it doesn't support
        // timeouts whose implementation scores one window of doc IDs at a time.
        s.Timeout = null;
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
        DoubleRange[] ranges = new DoubleRange[] { new DoubleRange("< 1", 0.0, true, 1.0, false), new DoubleRange("< 2", 0.0, true, 2.0, false), new DoubleRange("< 5", 0.0, true, 5.0, false), new DoubleRange("< 10", 0.0, true, 10.0, false), new DoubleRange("< 20", 0.0, true, 20.0, false), new DoubleRange("< 50", 0.0, true, 50.0, false) };
        Query fastMatchFilter;
        AtomicBoolean filterWasUsed = new AtomicBoolean();
        if (Random().NextBoolean())
        {
            // Sort of silly:
            Query @in = MatchAllDocsQuery.Instance;
            fastMatchFilter = new UsedQuery(@in, filterWasUsed);
        }
        else
        {
            fastMatchFilter = null;
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: fastMatchFilter=" + fastMatchFilter);
        }

        Facets facets;
        if (Random().NextBoolean())
        {
            facets = new DoubleRangeFacetCounts("field", vs, fc, fastMatchFilter, ranges);
        }
        else
        {
            facets = new DoubleRangeFacetCounts("field", MultiDoubleValuesSource.FromSingleValued(vs), fc, fastMatchFilter, ranges);
        }

        AssertEquals("dim=field path=[] value=3 childCount=6\n  < 1 (0)\n  < 2 (1)\n  < 5 (3)\n  < 10 (3)\n  < 20 (3)\n  < 50 (3)\n", facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=3 childCount=5\n  < 10 (3)\n  < 20 (3)\n  < 5 (3)\n  < 50 (3)\n  < 2 (1)\n", facets.GetTopChildren(5, "field").ToString());
        AssertTrue(fastMatchFilter == null || filterWasUsed.Get());

        DrillDownQuery ddq = new DrillDownQuery(config);
        if (Random().NextBoolean())
        {
            ddq.Add("field", ranges[1].GetQuery(fastMatchFilter, vs));
        }
        else
        {
            ddq.Add("field", ranges[1].GetQuery(fastMatchFilter, MultiDoubleValuesSource.FromSingleValued(vs)));
        }

        // Test simple drill-down:
        AssertEquals(1, s.Search(ddq, 10).TotalHits.Value);

        // Test drill-sideways after drill-down
        DrillSideways ds = new AnonymousDrillSideways1(vs, fastMatchFilter, ranges, s, config);

        DrillSidewaysResult dsr = ds.Search(ddq, 10);
        AssertEquals(1, dsr.Hits.TotalHits.Value);
        AssertEquals("dim=field path=[] value=3 childCount=6\n  < 1 (0)\n  < 2 (1)\n  < 5 (3)\n  < 10 (3)\n  < 20 (3)\n  < 50 (3)\n", dsr.Facets.GetAllChildren("field").ToString());
        AssertEquals("dim=field path=[] value=3 childCount=5\n  < 10 (3)\n  < 20 (3)\n  < 5 (3)\n  < 50 (3)\n  < 2 (1)\n", dsr.Facets.GetTopChildren(5, "field").ToString());

        writer.Dispose();
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousDrillSideways1(DoubleValuesSource vs, Query fastMatchFilter, DoubleRange[] ranges, IndexSearcher s, FacetsConfig config) : DrillSideways(s, config, (TaxonomyReader)null)
    {
        protected override Facets BuildFacetsResult(FacetsCollector drillDowns, FacetsCollector[] drillSideways, string[] drillSidewaysDims)
        {
            if (Asserts.Enabled && !(drillSideways.Length == 1))
                throw new InvalidOperationException("drillSideways.Length==1");
            return new DoubleRangeFacetCounts("field", MultiDoubleValuesSource.FromSingleValued(vs), drillSideways[0], fastMatchFilter, ranges);
        }

        protected override bool ScoreSubDocsAtOnce()
        {
            return Random().NextBoolean();
        }
    }

    public virtual void TestLongRangeEquals()
    {
        AssertEquals(new LongRange("field", -7, true, 17, false), new LongRange("field", -7, true, 17, false));
        AssertEquals(new LongRange("field", -7, true, 17, false).GetHashCode(), new LongRange("field", -7, true, 17, false).GetHashCode());
        AssertFalse(new LongRange("field", -7, true, 17, false).Equals(new LongRange("field", -7, true, 17, true)));
        AssertFalse(new LongRange("field", -7, true, 17, false).GetHashCode() == new LongRange("field", -7, true, 17, true).GetHashCode());
        AssertFalse(new LongRange("field", -7, true, 17, false).Equals(new LongRange("field", -7, true, 18, false)));
        AssertFalse(new LongRange("field", -7, true, 17, false).GetHashCode() == new LongRange("field", -7, true, 18, false).GetHashCode());
    }

    public virtual void TestDoubleRangeEquals()
    {
        AssertEquals(new DoubleRange("field", -7D, true, 17D, false), new DoubleRange("field", -7D, true, 17D, false));
        AssertEquals(new DoubleRange("field", -7D, true, 17D, false).GetHashCode(), new DoubleRange("field", -7D, true, 17D, false).GetHashCode());
        AssertFalse(new DoubleRange("field", -7D, true, 17D, false).Equals(new DoubleRange("field", -7D, true, 17D, true)));
        AssertFalse(new DoubleRange("field", -7D, true, 17D, false).GetHashCode() == new DoubleRange("field", -7D, true, 17D, true).GetHashCode());
        AssertFalse(new DoubleRange("field", -7D, true, 17D, false).Equals(new DoubleRange("field", -7D, true, 18D, false)));
        AssertFalse(new DoubleRange("field", -7D, true, 17D, false).GetHashCode() == new DoubleRange("field", -7D, true, 18, false).GetHashCode());
    }
}
