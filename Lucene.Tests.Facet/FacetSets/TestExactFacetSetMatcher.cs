using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet.FacetSets;

public class TestExactFacetSetMatcher : FacetTestCase
{
    private static readonly int FordOrd = 100;
    private static readonly int ToyotaOrd = 101;
    private static readonly int ChevyOrd = 102;
    private static readonly int NissanOrd = 103;
    private static readonly int[] ManufacturerOrds = new int[] { FordOrd, ToyotaOrd, ChevyOrd, NissanOrd };
    private static readonly int[] Years = new int[] { 2010, 2011, 2012 };

    public virtual void TestSimpleFacetSetMatching()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        // Ford-2010, Chevy-2011
        Document doc = new Document();
        doc.Add(FacetSetsField.Create("field", new LongFacetSet(FordOrd, 2010), new LongFacetSet(ChevyOrd, 2011)));
        w.AddDocument(doc);

        // Ford-2011, Chevy-2010
        doc = new Document();
        doc.Add(FacetSetsField.Create("field", new LongFacetSet(FordOrd, 2011), new LongFacetSet(ChevyOrd, 2010)));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, new ExactFacetSetMatcher("Ford 2010", new LongFacetSet(FordOrd, 2010)), new ExactFacetSetMatcher("Chevy 2011", new LongFacetSet(ChevyOrd, 2011)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(1, result.Value);
        AssertEquals(2, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford 2010", 1), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Chevy 2011", 1), result.LabelValues[1]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestLongFacetSetMatching()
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

        int numFord2010 = 0;
        int numChevy2011 = 0;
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
                if (FordOrd == facetSet.Values[0] && facetSet.Values[1] == 2010)
                {
                    ++numFord2010;
                    matchingDoc = true;
                }
                else if (ChevyOrd == facetSet.Values[0] && facetSet.Values[1] == 2011)
                {
                    ++numChevy2011;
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

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, new ExactFacetSetMatcher("Ford 2010", new LongFacetSet(FordOrd, 2010)), new ExactFacetSetMatcher("Chevy 2011", new LongFacetSet(ChevyOrd, 2011)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(2, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford 2010", numFord2010), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Chevy 2011", numChevy2011), result.LabelValues[1]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestIntFacetSetMatching()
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

        int numFord2010 = 0;
        int numChevy2011 = 0;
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
                if (FordOrd == facetSet.Values[0] && facetSet.Values[1] == 2010)
                {
                    ++numFord2010;
                    matchingDoc = true;
                }
                else if (ChevyOrd == facetSet.Values[0] && facetSet.Values[1] == 2011)
                {
                    ++numChevy2011;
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

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeInts, new ExactFacetSetMatcher("Ford 2010", new IntFacetSet(FordOrd, 2010)), new ExactFacetSetMatcher("Chevy 2011", new IntFacetSet(ChevyOrd, 2011)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(2, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford 2010", numFord2010), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Chevy 2011", numChevy2011), result.LabelValues[1]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestDoubleFacetSetMatching()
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

        int numFord2010 = 0;
        int numChevy2011 = 0;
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
                if (FordOrd == facetSet.Values[0] && facetSet.Values[1] == 2010.5)
                {
                    ++numFord2010;
                    matchingDoc = true;
                }
                else if (ChevyOrd == facetSet.Values[0] && facetSet.Values[1] == 2011.5)
                {
                    ++numChevy2011;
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

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, new ExactFacetSetMatcher("Ford 2010", new DoubleFacetSet(FordOrd, 2010.5)), new ExactFacetSetMatcher("Chevy 2011", new DoubleFacetSet(ChevyOrd, 2011.5)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(2, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford 2010", numFord2010), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Chevy 2011", numChevy2011), result.LabelValues[1]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestFloatFacetSetMatching()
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

        int numFord2010 = 0;
        int numChevy2011 = 0;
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
                if (FordOrd == facetSet.Values[0] && facetSet.Values[1] == 2010.5F)
                {
                    ++numFord2010;
                    matchingDoc = true;
                }
                else if (ChevyOrd == facetSet.Values[0] && facetSet.Values[1] == 2011.5F)
                {
                    ++numChevy2011;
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

        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeInts, new ExactFacetSetMatcher("Ford 2010", new FloatFacetSet(FordOrd, 2010.5F)), new ExactFacetSetMatcher("Chevy 2011", new FloatFacetSet(ChevyOrd, 2011.5F)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(2, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford 2010", numFord2010), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Chevy 2011", numChevy2011), result.LabelValues[1]);

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestLongFacetSetMatchingWithFastMatchQuery()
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

        int numFord2010 = 0;
        int numChevy2011 = 0;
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
                if (FordOrd == facetSet.Values[0] && facetSet.Values[1] == 2010)
                {
                    ++numFord2010;
                    matchingDoc = true;
                }
                else if (ChevyOrd == facetSet.Values[0] && facetSet.Values[1] == 2011)
                {
                    ++numChevy2011;
                    matchingDoc = true;
                }
            }

            numMatchingDocs += matchingDoc ? 1 : 0;
            doc.Add(FacetSetsField.Create("field", facetSets)); // field for aggregation
            // add fields for drill-down + fast matching
            AddFastMatchField("manufacturer", doc, facetSets, 0);
            AddFastMatchField("year", doc, facetSets, 1);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Query fastMatchQuery = new BooleanQuery.Builder().Add(CreateFastMatchQuery("manufacturer", FordOrd, ChevyOrd), Occur.Must).Add(CreateFastMatchQuery("year", 2010, 2011), Occur.Must).Build();
        Facets facets = new MatchingFacetSetsCounts("field", fc, DecodeLongs, fastMatchQuery, new ExactFacetSetMatcher("Ford 2010", new LongFacetSet(FordOrd, 2010)), new ExactFacetSetMatcher("Chevy 2011", new LongFacetSet(ChevyOrd, 2011)));

        FacetResult result = facets.GetAllChildren("field");

        AssertEquals("field", result.Dim);
        AssertEquals(0, result.Path.Length);
        AssertEquals(numMatchingDocs, result.Value);
        AssertEquals(2, result.ChildCount);

        AssertEquals(new LabelAndValue("Ford 2010", numFord2010), result.LabelValues[0]);
        AssertEquals(new LabelAndValue("Chevy 2011", numChevy2011), result.LabelValues[1]);

        r.Dispose();
        d.Dispose();
    }

    private static Query CreateFastMatchQuery(string field, params int[] values)
    {
        return new TermInSetQuery(field, values.Select(v => new BytesRef(JavaText.Format(v))).ToList());
    }

    private static void AddFastMatchField(string field, Document doc, LongFacetSet[] facetSets, int index)
    {
        foreach (long value in facetSets.Select(facetSet => facetSet.Values[index]).Distinct())
        {
            doc.Add(new StringField(field, JavaText.Format(value), Field.Store.No));
        }
    }
}
