using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Facet;

public class TestStringValueFacetCounts : FacetTestCase
{
    public virtual void TestBasicSingleValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("baz")));
        writer.AddDocument(doc);

        Dictionary<string, int> expectedCounts = new Dictionary<string, int> { { "foo", 2 }, { "bar", 2 }, { "baz", 1 } };
        int expectedTotalDocCount = 5;

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");
        CheckTopNFacetResult(expectedCounts, expectedTotalDocCount, searcher, state, 10, 2, 1, 0);

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    private void AssertEmptyFacetResult(FacetResult result)
    {
        AssertEquals(0, result.Path.Length);
        AssertEquals(0, result.Value);
        AssertEquals(0, result.ChildCount);
        AssertEquals(0, result.LabelValues.Length);
    }

    public virtual void TestEmptyMatchset()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        FacetsCollector facetsCollector = searcher.Search(MatchNoDocsQuery.Instance, new FacetsCollectorManager());
        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

        StringValueFacetCounts counts = new StringValueFacetCounts(state, facetsCollector);

        FacetResult top = counts.GetTopChildren(10, "field");
        AssertEmptyFacetResult(top);

        FacetResult all = counts.GetAllChildren("field");
        AssertEmptyFacetResult(all);

        AssertEquals(0, counts.GetSpecificValue("field", "foo"));

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    // See: LUCENE-10070
    public virtual void TestCountAll()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new StringField("id", "0", Field.Store.No));
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.No));
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.No));
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        writer.DeleteDocuments(new Term("id", "0"));

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

        StringValueFacetCounts facets = new StringValueFacetCounts(state);
        AssertEquals("dim=field path=[] value=2 childCount=2\n  bar (1)", facets.GetTopChildren(1, "field").ToString().Trim());

        AssertEquals("dim=field path=[] value=2 childCount=2\n  bar (1)\n  foo (1)", facets.GetTopChildren(10, "field").ToString().Trim());

        AssertFacetResult(facets.GetAllChildren("field"), "field", new string[0], 2, 2, new LabelAndValue[] { new LabelAndValue("bar", 1), new LabelAndValue("foo", 1) });

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    public virtual void TestBasicSingleValuedUsingSortedDoc()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new SortedDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedDocValuesField("field", new BytesRef("baz")));
        writer.AddDocument(doc);

        Dictionary<string, int> expectedCounts = new Dictionary<string, int> { { "foo", 2 }, { "bar", 2 }, { "baz", 1 } };
        int expectedTotalDocCount = 5;

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

        CheckTopNFacetResult(expectedCounts, expectedTotalDocCount, searcher, state, 10, 2, 1, 0);
        CheckAllChildrenFacetResult(expectedCounts, expectedTotalDocCount, searcher, state);

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    public virtual void TestBasicMultiValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("baz")));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("baz")));
        writer.AddDocument(doc);

        Dictionary<string, int> expectedCounts = new Dictionary<string, int> { { "foo", 2 }, { "bar", 1 }, { "baz", 2 } };
        int expectedTotalDocCount = 3;

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

        CheckTopNFacetResult(expectedCounts, expectedTotalDocCount, searcher, state, 10, 2, 1, 0);
        CheckAllChildrenFacetResult(expectedCounts, expectedTotalDocCount, searcher, state);

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    public virtual void TestSparseMultiSegmentCase()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Dictionary<string, int> expectedValueCounts = new Dictionary<string, int>();

        // Create two segments, each with only one doc that has a large number of SSDV field values.
        // This ensures "sparse" counting will occur in StringValueFacetCounts (i.e., small number
        // of hits relative to the field cardinality):
        Document doc = new Document();
        for (int i = 0; i < 100; i++)
        {
            doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo_" + i)));
            expectedValueCounts.Put("foo_" + i, 1);
        }

        writer.AddDocument(doc);
        writer.Commit();

        doc = new Document();
        for (int i = 0; i < 100; i++)
        {
            doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar_" + i)));
            expectedValueCounts.Put("bar_" + i, 1);
        }

        writer.AddDocument(doc);

        int expectedTotalDocCount = 2;

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

        CheckTopNFacetResult(expectedValueCounts, expectedTotalDocCount, searcher, state, 10, 2, 1, 0);
        CheckAllChildrenFacetResult(expectedValueCounts, expectedTotalDocCount, searcher, state);

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    public virtual void TestMissingSegment()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);
        writer.Commit();

        // segment with no values
        doc = new Document();
        writer.AddDocument(doc);
        writer.Commit();

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("baz")));
        writer.AddDocument(doc);
        writer.Commit();

        Dictionary<string, int> expectedCounts = new Dictionary<string, int> { { "foo", 1 }, { "bar", 1 }, { "baz", 1 } };
        int expectedTotalDocCount = 2;

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

        CheckTopNFacetResult(expectedCounts, expectedTotalDocCount, searcher, state, 10, 2, 1, 0);
        CheckAllChildrenFacetResult(expectedCounts, expectedTotalDocCount, searcher, state);

        IOUtils.Dispose(searcher.IndexReader, dir);
    }

    public virtual void TestStaleState()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("foo")));
        writer.AddDocument(doc);

        IndexReader reader = writer.GetReader();
        StringDocValuesReaderState state = new StringDocValuesReaderState(reader, "field");

        doc = new Document();
        doc.Add(new SortedSetDocValuesField("field", new BytesRef("bar")));
        writer.AddDocument(doc);

        IndexSearcher searcher = NewSearcher(writer.GetReader());
        writer.Dispose();

        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        // using a stale state
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => new StringValueFacetCounts(state, c));

        IOUtils.Dispose(reader, searcher.IndexReader, dir);
    }

    public virtual void TestRandom()
    {
        int fullIterations = LuceneTestCase.TestNightly ? 20 : 1;
        for (int iter = 0; iter < fullIterations; iter++)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);

            // Build up test data
            string[] tokens = GetRandomTokens(50); // 50 random values to pick from
            int numDocs = AtLeast(1000);
            int expectedTotalDocCount = 0;
            Dictionary<string, int> expected = new Dictionary<string, int>();
            for (int i = 0; i < numDocs; i++)
            {
                Document doc = new Document();
                // Sometimes we restrict docs to be single-valued, but most of the time they can have up to
                // 5:
                int maxValuesPerDoc;
                if (Random().NextInt(10) < 8)
                {
                    maxValuesPerDoc = 5;
                }
                else
                {
                    maxValuesPerDoc = 1;
                }

                int valCount = Random().NextInt(maxValuesPerDoc);
                HashSet<string> docVals = new HashSet<string>();
                for (int j = 0; j < valCount; j++)
                {
                    int tokenIdx = Random().NextInt(tokens.Length);
                    string val = tokens[tokenIdx];
                    // values should only be counted once per document
                    if (docVals.Contains(val) == false)
                    {
                        expected.Put(val, expected.GetOrDefault(val, 0) + 1);
                    }

                    docVals.Add(val);
                    doc.Add(new SortedSetDocValuesField("field", new BytesRef(val)));
                }
                // only docs with at least one value in the field should be counted in the total
                if (docVals.IsEmpty() == false)
                {
                    expectedTotalDocCount++;
                }

                writer.AddDocument(doc);
                if (Random().NextInt(10) == 0)
                {
                    writer.Commit(); // sometimes commit
                }
            }

            IndexSearcher searcher = NewSearcher(writer.GetReader());
            writer.Dispose();

            // run iterations with random values of topN
            int iterations = LuceneTestCase.TestNightly ? 10_000 : 50;
            int[] topNs = new int[iterations];
            for (int i = 0; i < iterations; i++)
            {
                topNs[i] = AtLeast(1);
            }

            StringDocValuesReaderState state = new StringDocValuesReaderState(searcher.IndexReader, "field");

            CheckTopNFacetResult(expected, expectedTotalDocCount, searcher, state, topNs);
            CheckAllChildrenFacetResult(expected, expectedTotalDocCount, searcher, state);

            IOUtils.Dispose(searcher.IndexReader, dir);
        }
    }

    private void CheckTopNFacetResult(Dictionary<string, int> expectedCounts, int expectedTotalDocsWithValue, IndexSearcher searcher, StringDocValuesReaderState state, params int[] topNs)
    {
        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        foreach (int topN in topNs)
        {
            StringValueFacetCounts facets;
            // should get the same result whether-or-not we provide a FacetsCollector since it's doing
            // a MatchAllDocsQuery:
            if (Random().NextBoolean())
            {
                facets = new StringValueFacetCounts(state, c);
            }
            else
            {
                facets = new StringValueFacetCounts(state);
            }

            // sort expected counts by count, value
            IList<KeyValuePair<string, int>> expectedCountsSorted = new List<KeyValuePair<string, int>>(expectedCounts.GetEntrySet());
            expectedCountsSorted.Sort(Comparer<KeyValuePair<string, int>>.Create((a, b) =>
            {
                int cmp = b.Value.CompareTo(a.Value); // high-to-low
                if (cmp == 0)
                {
                    cmp = string.CompareOrdinal(a.Key, b.Key); // low-to-high
                }

                return cmp;
            }));

            // number of labels we expect is the number with a non-zero count
            int expectedLabelCount = (int)expectedCountsSorted.Stream().Filter(e => e.GetValue() > 0).Count();

            // topN == 0 is intentionally unsupported
            if (topN == 0)
            {
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetTopChildren(topN, "field"));
                return;
            }

            FacetResult facetResult = facets.GetTopChildren(topN, "field");

            AssertEquals("field", facetResult.Dim);
            AssertEquals(0, facetResult.Path.Length);
            AssertEquals(expectedTotalDocsWithValue, facetResult.Value);
            AssertEquals(expectedLabelCount, facetResult.ChildCount);

            // getAllDims should return a singleton list with the same results as getTopChildren
            IList<FacetResult> allDims = facets.GetAllDims(topN);
            AssertEquals(1, allDims.Count);
            AssertEquals(facetResult, allDims[0]);

            // test default implementation of getTopDims
            IList<FacetResult> topNDimsResult = facets.GetTopDims(2, topN);
            AssertEquals(1, topNDimsResult.Count);
            AssertEquals(facetResult, topNDimsResult[0]);

            // test getAllDims(0)
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

            // This is a little strange, but we request all labels at this point so that when we
            // secondarily sort by label value in order to compare to the expected results, we have
            // all the values. See LUCENE-9991:
            int maxTopN = expectedCountsSorted.Count;
            facetResult = facets.GetTopChildren(maxTopN, "field");

            // also sort expected labels by count, value (these will be sorted by count, ord -- but since
            // we have no insight into the ordinals assigned to the values, we resort)
            Array.Sort(facetResult.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
            {
                int cmp = b.Value.LongValue.CompareTo(a.Value.LongValue); // high-to-low
                if (cmp == 0)
                {
                    cmp = string.CompareOrdinal(a.Label, b.Label); // low-to-high
                }

                return cmp;
            }));

            for (int i = 0; i < Math.Min(topN, maxTopN); i++)
            {
                string expectedKey = expectedCountsSorted[i].Key;
                int expectedValue = expectedCountsSorted[i].Value;
                AssertEquals(expectedKey, facetResult.LabelValues[i].Label);
                AssertEquals(expectedValue, facetResult.LabelValues[i].Value);
                // make sure getSpecificValue reports the same count
                AssertEquals(expectedValue, facets.GetSpecificValue("field", expectedKey));
            }

            // execute a "drill down" query on one of the values at random and make sure the total hits
            // match the expected count provided by faceting
            if (expectedCountsSorted.IsEmpty() == false)
            {
                DrillDownQuery q = new DrillDownQuery(new FacetsConfig());
                int randomTestValIdx = Random().NextInt(Math.Min(expectedCountsSorted.Count, topN));
                q.Add("field", expectedCountsSorted[randomTestValIdx].Key);
                searcher.Search(q, 1);
                AssertEquals(expectedCountsSorted[randomTestValIdx].Value, facetResult.LabelValues[randomTestValIdx].Value);
            }
        }
    }

    private void CheckAllChildrenFacetResult(Dictionary<string, int> expectedValueCounts, int expectedTotalDocsWithValue, IndexSearcher searcher, StringDocValuesReaderState state)
    {
        FacetsCollector c = searcher.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        StringValueFacetCounts facets;
        // should get the same result whether-or-not we provide a FacetsCollector since it's doing
        // a MatchAllDocsQuery:
        if (Random().NextBoolean())
        {
            facets = new StringValueFacetCounts(state, c);
        }
        else
        {
            facets = new StringValueFacetCounts(state);
        }

        IList<KeyValuePair<string, int>> expectedCountsSortedByValue = new List<KeyValuePair<string, int>>(expectedValueCounts.GetEntrySet());

        // sort expected counts by value, count
        expectedCountsSortedByValue.Sort(Comparer<KeyValuePair<string, int>>.Create((a, b) =>
        {
            int cmp = string.CompareOrdinal(a.Key, b.Key);
            return cmp != 0 ? cmp : a.Value.CompareTo(b.Value);
        }));

        FacetResult facetResult = facets.GetAllChildren("field");
        AssertEquals(expectedTotalDocsWithValue, facetResult.Value);

        // since we have no insight into the ordinals assigned to the values, we sort labels by value
        // and count in ascending order in order to compare with expected results
        Array.Sort(facetResult.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
        {
            int cmp = string.CompareOrdinal(a.Label, b.Label);
            return cmp != 0 ? cmp : a.Value.LongValue.CompareTo(b.Value.LongValue);
        }));

        for (int i = 0; i < expectedCountsSortedByValue.Count; i++)
        {
            string expectedKey = expectedCountsSortedByValue[i].Key;
            int expectedValue = expectedCountsSortedByValue[i].Value;
            AssertEquals(expectedKey, facetResult.LabelValues[i].Label);
            AssertEquals(expectedValue, facetResult.LabelValues[i].Value);
            // make sure getSpecificValue reports the same count
            AssertEquals(expectedValue, facets.GetSpecificValue("field", expectedKey));
        }
    }
}
