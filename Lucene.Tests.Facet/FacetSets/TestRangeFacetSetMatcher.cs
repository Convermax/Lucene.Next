using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Facet.FacetSets;

public class TestRangeFacetSetMatcher : FacetTestCase
{
    private static readonly int FordOrd = 100;
    private static readonly int ToyotaOrd = 101;
    private static readonly int ChevyOrd = 102;
    private static readonly int NissanOrd = 103;
    private static readonly int[] ManufacturerOrds = new int[] { FordOrd, ToyotaOrd, ChevyOrd, NissanOrd };
    private static readonly int[] Years = new int[] { 2010, 2011, 2012, 2013, 2014 };

    public virtual void TestLongRangeFacetSetMatching()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        IList<LongFacetSet> allSets = new List<LongFacetSet>();
        foreach (int manufacturerOrd in ManufacturerOrds)
        {
            foreach (int year in Years)
            {
                allSets.Add(new LongFacetSet(manufacturerOrd, year));
            }
        }

        int numFord2011_2013 = 0;
        int numFord2010_2014 = 0;
        int numFord2011_2014 = 0;
        int numFord2010_2013 = 0;
        int numMatchingDocs = 0;
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            int numSets = TestUtil.NextInt(Random(), 1, 4);
            Collections.Shuffle(allSets, Random());
            LongFacetSet[] facetSets = allSets.SubList(0, numSets).ToArray();
            bool matchingDoc = false;
            foreach (LongFacetSet facetSet in facetSets)
            {
                if (FordOrd != facetSet.Values[0])
                {
                    continue;
                }

                long year = facetSet.Values[1];
                if (year > 2010 && year < 2014)
                {
                    ++numFord2010_2013;
                    ++numFord2010_2014;
                    ++numFord2011_2013;
                    ++numFord2011_2014;
                    matchingDoc = true;
                }
                else if (year == 2014)
                {
                    ++numFord2010_2014;
                    ++numFord2011_2014;
                    matchingDoc = true;
                }
                else if (year == 2010)
                {
                    ++numFord2010_2014;
                    ++numFord2010_2013;
                    matchingDoc = true;
                }
            }

            numMatchingDocs += matchingDoc ? 1 : 0;
            doc.Add(FacetSetsField.Create("field", facetSets));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, new RangeFacetSetMatcher("Ford [2010-2014]", SingleLong(FordOrd), LongRange(2010, true, 2014, true)), new RangeFacetSetMatcher("Ford (2010-2014]", SingleLong(FordOrd), LongRange(2010, false, 2014, true)), new RangeFacetSetMatcher("Ford [2010-2014)", SingleLong(FordOrd), LongRange(2010, true, 2014, false)), new RangeFacetSetMatcher("Ford (2010-2014)", SingleLong(FordOrd), LongRange(2010, false, 2014, false)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(4, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford [2010-2014]", numFord2010_2014), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Ford (2010-2014]", numFord2011_2014), result.LabelValues[1]);
        AssertEquals(new LabelAndValue("Ford [2010-2014)", numFord2010_2013), result.LabelValues[2]);
        AssertEquals(new LabelAndValue("Ford (2010-2014)", numFord2011_2013), result.LabelValues[3]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestIntRangeFacetSetMatching()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        IList<IntFacetSet> allSets = new List<IntFacetSet>();
        foreach (int manufacturerOrd in ManufacturerOrds)
        {
            foreach (int year in Years)
            {
                allSets.Add(new IntFacetSet(manufacturerOrd, year));
            }
        }

        int numFord2011_2013 = 0;
        int numFord2010_2014 = 0;
        int numFord2011_2014 = 0;
        int numFord2010_2013 = 0;
        int numMatchingDocs = 0;
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            int numSets = TestUtil.NextInt(Random(), 1, 4);
            Collections.Shuffle(allSets, Random());
            IntFacetSet[] facetSets = allSets.SubList(0, numSets).ToArray();
            bool matchingDoc = false;
            foreach (IntFacetSet facetSet in facetSets)
            {
                if (FordOrd != facetSet.Values[0])
                {
                    continue;
                }

                int year = facetSet.Values[1];
                if (year > 2010 && year < 2014)
                {
                    ++numFord2010_2013;
                    ++numFord2010_2014;
                    ++numFord2011_2013;
                    ++numFord2011_2014;
                    matchingDoc = true;
                }
                else if (year == 2014)
                {
                    ++numFord2010_2014;
                    ++numFord2011_2014;
                    matchingDoc = true;
                }
                else if (year == 2010)
                {
                    ++numFord2010_2014;
                    ++numFord2010_2013;
                    matchingDoc = true;
                }
            }

            numMatchingDocs += matchingDoc ? 1 : 0;
            doc.Add(FacetSetsField.Create("field", facetSets));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeInts, new RangeFacetSetMatcher("Ford [2010-2014]", SingleLong(FordOrd), LongRange(2010, true, 2014, true)), new RangeFacetSetMatcher("Ford (2010-2014]", SingleLong(FordOrd), LongRange(2010, false, 2014, true)), new RangeFacetSetMatcher("Ford [2010-2014)", SingleLong(FordOrd), LongRange(2010, true, 2014, false)), new RangeFacetSetMatcher("Ford (2010-2014)", SingleLong(FordOrd), LongRange(2010, false, 2014, false)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(4, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford [2010-2014]", numFord2010_2014), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Ford (2010-2014]", numFord2011_2014), result.LabelValues[1]);
        AssertEquals(new LabelAndValue("Ford [2010-2014)", numFord2010_2013), result.LabelValues[2]);
        AssertEquals(new LabelAndValue("Ford (2010-2014)", numFord2011_2013), result.LabelValues[3]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestDoubleRangeFacetSetMatching()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        IList<DoubleFacetSet> allSets = new List<DoubleFacetSet>();
        foreach (int manufacturerOrd in ManufacturerOrds)
        {
            foreach (int year in Years)
            {
                allSets.Add(new DoubleFacetSet(manufacturerOrd, year + 0.5));
            }
        }

        int numFord2011_2014 = 0;
        int numFord2010_2015 = 0;
        int numFord2011_2015 = 0;
        int numFord2010_2014 = 0;
        int numMatchingDocs = 0;
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            int numSets = TestUtil.NextInt(Random(), 1, 4);
            Collections.Shuffle(allSets, Random());
            DoubleFacetSet[] facetSets = allSets.SubList(0, numSets).ToArray();
            bool matchingDoc = false;
            foreach (DoubleFacetSet facetSet in facetSets)
            {
                if (DoubleUtils.Compare(FordOrd, facetSet.Values[0]) != 0)
                {
                    continue;
                }

                double year = facetSet.Values[1];
                if (year > 2010.5 && year < 2014.5)
                {
                    ++numFord2010_2014;
                    ++numFord2010_2015;
                    ++numFord2011_2014;
                    ++numFord2011_2015;
                    matchingDoc = true;
                }
                else if (year == 2014.5)
                {
                    ++numFord2010_2015;
                    ++numFord2011_2015;
                    matchingDoc = true;
                }
                else if (year == 2010.5)
                {
                    ++numFord2010_2015;
                    ++numFord2010_2014;
                    matchingDoc = true;
                }
            }

            numMatchingDocs += matchingDoc ? 1 : 0;
            doc.Add(FacetSetsField.Create("field", facetSets));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, new RangeFacetSetMatcher("Ford [2010-2015]", SingleDouble(FordOrd), DoubleRange(2010.0, true, 2015.0, true)), new RangeFacetSetMatcher("Ford (2011-2015]", SingleDouble(FordOrd), DoubleRange(2011.0, false, 2015.0, true)), new RangeFacetSetMatcher("Ford [2010-2014)", SingleDouble(FordOrd), DoubleRange(2010.0, true, 2014.0, false)), new RangeFacetSetMatcher("Ford (2011-2014)", SingleDouble(FordOrd), DoubleRange(2011.0, false, 2014.0, false)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(4, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford [2010-2015]", numFord2010_2015), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Ford (2011-2015]", numFord2011_2015), result.LabelValues[1]);
        AssertEquals(new LabelAndValue("Ford [2010-2014)", numFord2010_2014), result.LabelValues[2]);
        AssertEquals(new LabelAndValue("Ford (2011-2014)", numFord2011_2014), result.LabelValues[3]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestFloatRangeFacetSetMatching()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        IList<FloatFacetSet> allSets = new List<FloatFacetSet>();
        foreach (int manufacturerOrd in ManufacturerOrds)
        {
            foreach (int year in Years)
            {
                allSets.Add(new FloatFacetSet(manufacturerOrd, year + 0.5F));
            }
        }

        int numFord2011_2014 = 0;
        int numFord2010_2015 = 0;
        int numFord2011_2015 = 0;
        int numFord2010_2014 = 0;
        int numMatchingDocs = 0;
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            int numSets = TestUtil.NextInt(Random(), 1, 4);
            Collections.Shuffle(allSets, Random());
            FloatFacetSet[] facetSets = allSets.SubList(0, numSets).ToArray();
            bool matchingDoc = false;
            foreach (FloatFacetSet facetSet in facetSets)
            {
                if (DoubleUtils.Compare(FordOrd, facetSet.Values[0]) != 0)
                {
                    continue;
                }

                double year = facetSet.Values[1];
                if (year > 2010.5F && year < 2014.5F)
                {
                    ++numFord2010_2014;
                    ++numFord2010_2015;
                    ++numFord2011_2014;
                    ++numFord2011_2015;
                    matchingDoc = true;
                }
                else if (year == 2014.5F)
                {
                    ++numFord2010_2015;
                    ++numFord2011_2015;
                    matchingDoc = true;
                }
                else if (year == 2010.5F)
                {
                    ++numFord2010_2015;
                    ++numFord2010_2014;
                    matchingDoc = true;
                }
            }

            numMatchingDocs += matchingDoc ? 1 : 0;
            doc.Add(FacetSetsField.Create("field", facetSets));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeInts, new RangeFacetSetMatcher("Ford [2010-2015]", SingleFloat(FordOrd), FloatRange(2010.0F, true, 2015.0F, true)), new RangeFacetSetMatcher("Ford (2010-2015]", SingleFloat(FordOrd), FloatRange(2010.5F, false, 2015.0F, true)), new RangeFacetSetMatcher("Ford [2010-2014)", SingleFloat(FordOrd), FloatRange(2010.0F, true, 2014.0F, false)), new RangeFacetSetMatcher("Ford (2011-2014)", SingleFloat(FordOrd), FloatRange(2011.0F, false, 2014.0F, false)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(4, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford [2010-2015]", numFord2010_2015), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Ford (2010-2015]", numFord2011_2015), result.LabelValues[1]);
        AssertEquals(new LabelAndValue("Ford [2010-2014)", numFord2010_2014), result.LabelValues[2]);
        AssertEquals(new LabelAndValue("Ford (2011-2014)", numFord2011_2014), result.LabelValues[3]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestLongRangeFacetSetMatchingWithFastMatchQuery()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        IList<LongFacetSet> allSets = new List<LongFacetSet>();
        foreach (int manufacturerOrd in ManufacturerOrds)
        {
            foreach (int year in Years)
            {
                allSets.Add(new LongFacetSet(manufacturerOrd, year));
            }
        }

        int numFord2011_2013 = 0;
        int numFord2010_2014 = 0;
        int numFord2011_2014 = 0;
        int numFord2010_2013 = 0;
        int numMatchingDocs = 0;
        for (int i = 0; i < 100; i++)
        {
            Document doc = new Document();
            int numSets = TestUtil.NextInt(Random(), 1, 4);
            Collections.Shuffle(allSets, Random());
            LongFacetSet[] facetSets = allSets.SubList(0, numSets).ToArray();
            bool matchingDoc = false;
            foreach (LongFacetSet facetSet in facetSets)
            {
                if (FordOrd != facetSet.Values[0])
                {
                    continue;
                }

                long year = facetSet.Values[1];
                if (year > 2010 && year < 2014)
                {
                    ++numFord2010_2013;
                    ++numFord2010_2014;
                    ++numFord2011_2013;
                    ++numFord2011_2014;
                    matchingDoc = true;
                }
                else if (year == 2014)
                {
                    ++numFord2010_2014;
                    ++numFord2011_2014;
                    matchingDoc = true;
                }
                else if (year == 2010)
                {
                    ++numFord2010_2014;
                    ++numFord2010_2013;
                    matchingDoc = true;
                }
            }

            numMatchingDocs += matchingDoc ? 1 : 0;
            doc.Add(FacetSetsField.Create("field", facetSets));
            // add fields for drill-down + fast matching
            AddFastMatchField("manufacturer", doc, facetSets, 0);
            AddFastMatchField("year", doc, facetSets, 1);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Query fastMatchQuery = new BooleanQuery.Builder().Add(CreateFastMatchQuery("manufacturer", FordOrd, FordOrd), Occur.Must).Add(CreateFastMatchQuery("year", 2010, 2014), Occur.Must).Build();
        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, fastMatchQuery, new RangeFacetSetMatcher("Ford [2010-2014]", SingleLong(FordOrd), LongRange(2010, true, 2014, true)), new RangeFacetSetMatcher("Ford (2010-2014]", SingleLong(FordOrd), LongRange(2010, false, 2014, true)), new RangeFacetSetMatcher("Ford [2010-2014)", SingleLong(FordOrd), LongRange(2010, true, 2014, false)), new RangeFacetSetMatcher("Ford (2010-2014)", SingleLong(FordOrd), LongRange(2010, false, 2014, false)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(4, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford [2010-2014]", numFord2010_2014), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Ford (2010-2014]", numFord2011_2014), result.LabelValues[1]);
        AssertEquals(new LabelAndValue("Ford [2010-2014)", numFord2010_2013), result.LabelValues[2]);
        AssertEquals(new LabelAndValue("Ford (2010-2014)", numFord2011_2013), result.LabelValues[3]);

        r.Dispose();
        d.Dispose();
    }

    private static DimRange SingleLong(long value)
    {
        return DimRange.FromLongs(value, true, value, true);
    }

    private static DimRange LongRange(long min, bool minExclusive, long max, bool maxExclusive)
    {
        return DimRange.FromLongs(min, minExclusive, max, maxExclusive);
    }

    private static DimRange SingleDouble(double value)
    {
        return DimRange.FromDoubles(value, true, value, true);
    }

    private static DimRange DoubleRange(double min, bool minExclusive, double max, bool maxExclusive)
    {
        return DimRange.FromDoubles(min, minExclusive, max, maxExclusive);
    }

    private static DimRange SingleFloat(float value)
    {
        return DimRange.FromFloats(value, true, value, true);
    }

    private static DimRange FloatRange(float min, bool minExclusive, float max, bool maxExclusive)
    {
        return DimRange.FromFloats(min, minExclusive, max, maxExclusive);
    }

    private static Query CreateFastMatchQuery(string field, long min, long max)
    {
        return Lucene.Documents.LongRange.NewIntersectsQuery(field, new long[] { min }, new long[] { max });
    }

    private static void AddFastMatchField(string field, Document doc, LongFacetSet[] facetSets, int index)
    {
        long min = Arrays.Stream(facetSets).MapToLong(facetSet => facetSet.Values[index]).Min().OrElseThrow();
        long max = Arrays.Stream(facetSets).MapToLong(facetSet => facetSet.Values[index]).Max().OrElseThrow();
        doc.Add(new LongPoint(field, min, max));
    }
}
