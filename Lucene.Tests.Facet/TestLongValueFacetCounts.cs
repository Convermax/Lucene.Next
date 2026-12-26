using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Facet;

/// <summary>
/// Tests long value facets.
/// </summary>
public class TestLongValueFacetCounts : FacetTestCase
{
    public virtual void TestBasic()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        for (long l = 0; l < 100; l++)
        {
            Document docLoop = new Document();
            docLoop.Add(new NumericDocValuesField("field", l % 5));
            w.AddDocument(docLoop);
        }

        // Also add Long.MAX_VALUE
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("field", long.MaxValue));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        LongValueFacetCounts facets = new LongValueFacetCounts("field", fc);

        FacetResult result = facets.AllChildrenSortByValue;
        AssertEquals("dim=field path=[] value=101 childCount=6\n  0 (20)\n  1 (20)\n  2 (20)\n  3 (20)\n  " + "4 (20)\n  9223372036854775807 (1)\n", result.ToString());

        FacetResult topChildrenResult = facets.GetTopChildren(2, "field");
        AssertEquals("dim=field path=[] value=101 childCount=6\n  0 (20)\n  1 (20)\n", topChildrenResult.ToString());

        AssertFacetResult(facets.GetAllChildren("field"), "field", new string[0], 6, 101, new LabelAndValue("0", 20), new LabelAndValue("1", 20), new LabelAndValue("2", 20), new LabelAndValue("3", 20), new LabelAndValue("4", 20), new LabelAndValue("9223372036854775807", 1));

        r.Dispose();
        d.Dispose();
    }

    // See: LUCENE-10070
    public virtual void TestCountAll()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);

        for (int i = 0; i < 10; i++)
        {
            Document doc = new Document();
            doc.Add(new StringField("id", JavaText.Format(i), Field.Store.No));
            doc.Add(new NumericDocValuesField("field", i % 2));
            w.AddDocument(doc);
        }

        w.DeleteDocuments(new Term("id", "0"));

        IndexReader r = w.GetReader();
        w.Dispose();

        LongValueFacetCounts facets = new LongValueFacetCounts("field", r);

        FacetResult result = facets.AllChildrenSortByValue;
        AssertEquals("dim=field path=[] value=9 childCount=2\n  0 (4)\n  1 (5)\n", result.ToString());
        result = facets.GetTopChildren(10, "field");
        AssertEquals("dim=field path=[] value=9 childCount=2\n  1 (5)\n  0 (4)\n", result.ToString());

        AssertFacetResult(facets.GetAllChildren("field"), "field", new string[0], 2, 9, new LabelAndValue("0", 4), new LabelAndValue("1", 5));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestOnlyBigLongs()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        for (long l = 0; l < 3; l++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("field", long.MaxValue - l));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        LongValueFacetCounts facets = new LongValueFacetCounts("field", fc);

        FacetResult result = facets.AllChildrenSortByValue;

        AssertFacetResult(facets.GetAllChildren("field"), "field", new string[0], 3, 3, new LabelAndValue("9223372036854775805", 1), new LabelAndValue("9223372036854775806", 1), new LabelAndValue("9223372036854775807", 1));

        // since we have no insight into the value order in the hashMap, we sort labels by value and
        // count in
        // ascending order in order to compare with expected results
        Array.Sort(result.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
        {
            int cmp = string.CompareOrdinal(a.Label, b.Label);
            return cmp != 0 ? cmp : a.Value.LongValue.CompareTo(b.Value.LongValue);
        }));

        AssertEquals("dim=field path=[] value=3 childCount=3\n  9223372036854775805 (1)\n  " + "9223372036854775806 (1)\n  9223372036854775807 (1)\n", result.ToString());
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestGetAllDims()
    {
        Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        for (long l = 0; l < 100; l++)
        {
            Document docLoop = new Document();
            docLoop.Add(new NumericDocValuesField("field", l % 5));
            w.AddDocument(docLoop);
        }

        // Also add Long.MAX_VALUE
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("field", long.MaxValue));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);
        FacetsCollector fc = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());

        Facets facets = new LongValueFacetCounts("field", fc);

        IList<FacetResult> result = facets.GetAllDims(10);
        AssertEquals(1, result.Count);
        AssertEquals("dim=field path=[] value=101 childCount=6\n  0 (20)\n  1 (20)\n  2 (20)\n  " + "3 (20)\n  4 (20)\n  9223372036854775807 (1)\n", result[0].ToString());

        // test default implementation of getTopDims
        IList<FacetResult> getTopDimResult = facets.GetTopDims(1, 1);
        AssertEquals(1, getTopDimResult.Count);
        AssertEquals("dim=field path=[] value=101 childCount=6\n  0 (20)\n", getTopDimResult[0].ToString());

        // test getTopDims(10, 10) and expect same results from getAllDims(10)
        IList<FacetResult> allDimsResults = facets.GetTopDims(10, 10);
        AssertEquals(result, allDimsResults);

        // test getTopDims(0, 1)
        IList<FacetResult> topDimsResults2 = facets.GetTopDims(0, 1);
        AssertEquals(0, topDimsResults2.Count);
        // test getAllDims(0)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => facets.GetAllDims(0));

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestRandomSingleValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int docCount = AtLeast(1000);
        double missingChance = Random().NextDouble();
        long maxValue;
        if (Random().NextBoolean())
        {
            maxValue = Random().NextLong() & long.MaxValue;
        }
        else
        {
            maxValue = Random().NextInt(1000);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: valueCount=" + docCount + " valueRange=-" + maxValue + "-" + maxValue + " missingChance=" + JavaText.Format(missingChance));
        }

        long?[] values = new long?[docCount];
        int missingCount = 0;
        for (int i = 0; i < docCount; i++)
        {
            Document doc = new Document();
            doc.Add(new IntPoint("id", i));
            if (Random().NextDouble() > missingChance)
            {
                long value = TestUtil.NextLong(Random(), -maxValue, maxValue);
                doc.Add(new NumericDocValuesField("field", value));
                values[i] = value;
            }
            else
            {
                missingCount++;
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);

        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter);
                JavaSystem.Out.Println("  test all docs");
            }

            // all docs
            Dictionary<long, int> expected = new Dictionary<long, int>();
            int expectedChildCount = 0;
            for (int i = 0; i < docCount; i++)
            {
                if (values[i] != null)
                {
                    if (!expected.TryGetValue(values[i].Value, out int curCount))
                    {
                        curCount = 0;
                        expectedChildCount++;
                    }

                    expected[values[i].Value] = curCount + 1;
                }
            }

            IList<KeyValuePair<long, int>> expectedCounts = new List<KeyValuePair<long, int>>(expected.GetEntrySet());

            // sort by value
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) => a.Key.CompareTo(b.Key)));

            LongValueFacetCounts facetCounts;
            if (Random().NextBoolean())
            {
                FacetsCollector fcLocal = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
                if (Random().NextBoolean())
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  use value source");
                    }

                    if (Random().NextBoolean())
                    {
                        facetCounts = new LongValueFacetCounts("field", LongValuesSource.FromLongField("field"), fcLocal);
                    }
                    else if (Random().NextBoolean())
                    {
                        facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromLongField("field"), fcLocal);
                    }
                    else
                    {
                        facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("field")), fcLocal);
                    }
                }
                else
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  use doc values");
                    }

                    facetCounts = new LongValueFacetCounts("field", fcLocal);
                }
            }
            else
            {
                // optimized count all:
                if (Random().NextBoolean())
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  count all value source");
                    }

                    if (Random().NextBoolean())
                    {
                        facetCounts = new LongValueFacetCounts("field", LongValuesSource.FromLongField("field"), r);
                    }
                    else if (Random().NextBoolean())
                    {
                        facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromLongField("field"), r);
                    }
                    else
                    {
                        facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("field")), r);
                    }
                }
                else
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  count all doc values");
                    }

                    facetCounts = new LongValueFacetCounts("field", r);
                }
            }

            FacetResult actual = facetCounts.AllChildrenSortByValue;
            AssertSame("all docs, sort facets by value", expectedCounts, expectedChildCount, docCount - missingCount, actual, int.MaxValue);

            // test getAllChildren
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) =>
            {
                int cmp = a.Key.CompareTo(b.Key);
                return cmp != 0 ? cmp : a.Value.CompareTo(b.Value);
            }));
            FacetResult allChildren = facetCounts.GetAllChildren("field");
            // sort labels by value, count in ascending order
            Array.Sort(allChildren.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
            {
                int cmp = string.CompareOrdinal(a.Label, b.Label);
                return cmp != 0 ? cmp : a.Value.LongValue.CompareTo(b.Value.LongValue);
            }));
            AssertSame("test getAllChildren", expectedCounts, expectedChildCount, docCount - missingCount, actual, int.MaxValue);

            // sort by count
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) =>
            {
                int cmp = b.Value.CompareTo(a.Value);
                if (cmp == 0)
                {
                    // tie break by value
                    cmp = a.Key.CompareTo(b.Key);
                }

                return cmp;
            }));
            int topN;
            if (Random().NextBoolean())
            {
                topN = docCount;
            }
            else
            {
                topN = Random().NextInt(1, docCount);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  topN=" + topN);
            }

            actual = facetCounts.GetTopChildren(topN, "field");
            AssertSame("all docs, sort facets by count", expectedCounts, expectedChildCount, docCount - missingCount, actual, topN);

            // subset of docs
            int minId = Random().NextInt(docCount);
            int maxId = Random().NextInt(docCount);
            if (minId > maxId)
            {
                int tmp = minId;
                minId = maxId;
                maxId = tmp;
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  test id range " + minId + "-" + maxId);
            }

            FacetsCollector fc = s.Search(IntPoint.NewRangeQuery("id", minId, maxId), new FacetsCollectorManager());
            if (Random().NextBoolean())
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  use doc values");
                }

                facetCounts = new LongValueFacetCounts("field", fc);
            }
            else
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  use value source");
                }

                if (Random().NextBoolean())
                {
                    facetCounts = new LongValueFacetCounts("field", LongValuesSource.FromLongField("field"), fc);
                }
                else if (Random().NextBoolean())
                {
                    facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromLongField("field"), fc);
                }
                else
                {
                    facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromSingleValued(LongValuesSource.FromLongField("field")), fc);
                }
            }

            expected = new Dictionary<long, int>();
            expectedChildCount = 0;
            int totCount = 0;
            for (int i = minId; i <= maxId; i++)
            {
                if (values[i] != null)
                {
                    totCount++;
                    if (!expected.TryGetValue(values[i].Value, out int curCount))
                    {
                        expectedChildCount++;
                        curCount = 0;
                    }

                    expected[values[i].Value] = curCount + 1;
                }
            }

            expectedCounts = new List<KeyValuePair<long, int>>(expected.GetEntrySet());

            // sort by value
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) => a.Key.CompareTo(b.Key)));
            actual = facetCounts.AllChildrenSortByValue;
            AssertSame("id " + minId + "-" + maxId + ", sort facets by value", expectedCounts, expectedChildCount, totCount, actual, int.MaxValue);

            // sort by count
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) =>
            {
                int cmp = b.Value.CompareTo(a.Value);
                if (cmp == 0)
                {
                    // tie break by value
                    cmp = a.Key.CompareTo(b.Key);
                }

                return cmp;
            }));
            if (Random().NextBoolean())
            {
                topN = docCount;
            }
            else
            {
                topN = Random().NextInt(1, docCount);
            }

            actual = facetCounts.GetTopChildren(topN, "field");
            AssertSame("id " + minId + "-" + maxId + ", sort facets by count", expectedCounts, expectedChildCount, totCount, actual, topN);
        }

        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomMultiValued()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        int docCount = AtLeast(1000);
        double missingChance = Random().NextDouble();

        // sometimes exercise codec optimizations when a claimed multi valued field is in fact single
        // valued:
        bool allSingleValued = Rarely();
        long maxValue;

        if (Random().NextBoolean())
        {
            maxValue = Random().NextLong() & long.MaxValue;
        }
        else
        {
            maxValue = Random().NextInt(1000);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: valueCount=" + docCount + " valueRange=-" + maxValue + "-" + maxValue + " missingChance=" + JavaText.Format(missingChance) + " allSingleValued=" + JavaText.Format(allSingleValued));
        }

        long[][] values = new long[docCount][];
        for (int i = 0; i < docCount; i++)
        {
            Document doc = new Document();
            doc.Add(new IntPoint("id", i));
            if (Random().NextDouble() > missingChance)
            {
                if (allSingleValued)
                {
                    values[i] = new long[1];
                }
                else
                {
                    values[i] = new long[TestUtil.NextInt(Random(), 1, 5)];
                }

                for (int j = 0; j < values[i].Length; j++)
                {
                    long value = TestUtil.NextLong(Random(), -maxValue, maxValue);
                    values[i][j] = value;
                    doc.Add(new SortedNumericDocValuesField("field", value));
                }

                if (Verbose)
                {
                    JavaSystem.Out.Println("  doc=" + i + " values=" + Arrays.ToString(values[i]));
                }

                // sort values to enable duplicate detection by comparing with the previous value
                Arrays.Sort(values[i]);
            }
            else
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("  doc=" + i + " missing values");
                }
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();

        IndexSearcher s = NewSearcher(r);

        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter);
                JavaSystem.Out.Println("  test all docs");
            }

            // all docs
            Dictionary<long, int> expected = new Dictionary<long, int>();
            int expectedTotalCount = 0;
            for (int i = 0; i < docCount; i++)
            {
                if (values[i] != null && values[i].Length > 0)
                {
                    expectedTotalCount++;
                    SetExpectedFrequencies(values[i], expected);
                }
            }

            IList<KeyValuePair<long, int>> expectedCounts = new List<KeyValuePair<long, int>>(expected.GetEntrySet());
            int expectedChildCount = expected.Count;

            // sort by value
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) => a.Key.CompareTo(b.Key)));

            LongValueFacetCounts facetCounts;
            if (Random().NextBoolean())
            {
                FacetsCollector fcLocal = s.Search(MatchAllDocsQuery.Instance, new FacetsCollectorManager());
                if (Verbose)
                {
                    JavaSystem.Out.Println("  use doc values");
                }

                if (Random().NextBoolean())
                {
                    facetCounts = new LongValueFacetCounts("field", fcLocal);
                }
                else
                {
                    facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromLongField("field"), fcLocal);
                }
            }
            else
            {
                // optimized count all:
                if (Verbose)
                {
                    JavaSystem.Out.Println("  count all doc values");
                }

                if (Random().NextBoolean())
                {
                    facetCounts = new LongValueFacetCounts("field", r);
                }
                else
                {
                    facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromLongField("field"), r);
                }
            }

            FacetResult actual = facetCounts.AllChildrenSortByValue;
            AssertSame("all docs, sort facets by value", expectedCounts, expectedChildCount, expectedTotalCount, actual, int.MaxValue);

            // test getAllChildren
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) =>
            {
                int cmp = a.Key.CompareTo(b.Key);
                return cmp != 0 ? cmp : a.Value.CompareTo(b.Value);
            }));
            FacetResult allChildren = facetCounts.GetAllChildren("field");
            // sort labels by value, count in ascending order
            Array.Sort(allChildren.LabelValues, Comparer<LabelAndValue>.Create((a, b) =>
            {
                int cmp = string.CompareOrdinal(a.Label, b.Label);
                return cmp != 0 ? cmp : a.Value.LongValue.CompareTo(b.Value.LongValue);
            }));
            AssertSame("test getAllChildren", expectedCounts, expectedChildCount, expectedTotalCount, actual, int.MaxValue);

            // sort by count
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) =>
            {
                int cmp = b.Value.CompareTo(a.Value);
                if (cmp == 0)
                {
                    // tie break by value
                    cmp = a.Key.CompareTo(b.Key);
                }

                return cmp;
            }));
            int topN;
            if (Random().NextBoolean())
            {
                topN = docCount;
            }
            else
            {
                topN = Random().NextInt(1, docCount);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  topN=" + topN);
            }

            actual = facetCounts.GetTopChildren(topN, "field");
            AssertSame("all docs, sort facets by count", expectedCounts, expectedChildCount, expectedTotalCount, actual, topN);

            // subset of docs
            int minId = Random().NextInt(docCount);
            int maxId = Random().NextInt(docCount);
            if (minId > maxId)
            {
                int tmp = minId;
                minId = maxId;
                maxId = tmp;
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  test id range " + minId + "-" + maxId);
            }

            FacetsCollector fc = s.Search(IntPoint.NewRangeQuery("id", minId, maxId), new FacetsCollectorManager());
            if (Random().NextBoolean())
            {
                facetCounts = new LongValueFacetCounts("field", fc);
            }
            else
            {
                facetCounts = new LongValueFacetCounts("field", MultiLongValuesSource.FromLongField("field"), fc);
            }

            expected = new Dictionary<long, int>();
            expectedTotalCount = 0;
            for (int i = minId; i <= maxId; i++)
            {
                if (values[i] != null && values[i].Length > 0)
                {
                    expectedTotalCount++;
                    SetExpectedFrequencies(values[i], expected);
                }
            }

            expectedCounts = new List<KeyValuePair<long, int>>(expected.GetEntrySet());
            expectedChildCount = expected.Count;

            // sort by value
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) => a.Key.CompareTo(b.Key)));
            actual = facetCounts.AllChildrenSortByValue;
            AssertSame("id " + minId + "-" + maxId + ", sort facets by value", expectedCounts, expectedChildCount, expectedTotalCount, actual, int.MaxValue);

            // sort by count
            expectedCounts.Sort(Comparer<KeyValuePair<long, int>>.Create((a, b) =>
            {
                int cmp = b.Value.CompareTo(a.Value);
                if (cmp == 0)
                {
                    // tie break by value
                    cmp = a.Key.CompareTo(b.Key);
                }

                return cmp;
            }));
            if (Random().NextBoolean())
            {
                topN = docCount;
            }
            else
            {
                topN = Random().NextInt(1, docCount);
            }

            actual = facetCounts.GetTopChildren(topN, "field");
            AssertSame("id " + minId + "-" + maxId + ", sort facets by count", expectedCounts, expectedChildCount, expectedTotalCount, actual, topN);
        }

        r.Dispose();
        dir.Dispose();
    }

    private void SetExpectedFrequencies(long[] values, Dictionary<long, int> expected)
    {
        long previousValue = 0;
        for (int j = 0; j < values.Length; j++)
        {
            if (j == 0 || previousValue != values[j])
            {
                int curCount = expected.GetValueOrDefault(values[j], 0);
                expected[values[j]] = curCount + 1;
            }

            previousValue = values[j];
        }
    }

    private static void AssertSame(string desc, IList<KeyValuePair<long, int>> expectedCounts, int expectedChildCount, int expectedTotalCount, FacetResult actual, int topN)
    {
        int expectedTopN = Math.Min(topN, expectedCounts.Count);
        if (Verbose)
        {
            JavaSystem.Out.Println("  expected topN=" + expectedTopN);
            for (int i = 0; i < expectedTopN; i++)
            {
                JavaSystem.Out.Println("    " + i + ": value=" + expectedCounts[i].Key + " count=" + expectedCounts[i].Value);
            }

            JavaSystem.Out.Println("  actual topN=" + actual.LabelValues.Length);
            for (int i = 0; i < actual.LabelValues.Length; i++)
            {
                JavaSystem.Out.Println("    " + i + ": value=" + actual.LabelValues[i].Label + " count=" + actual.LabelValues[i].Value);
            }
        }

        AssertEquals(desc + ": topN", expectedTopN, actual.LabelValues.Length);
        AssertEquals(desc + ": childCount", expectedChildCount, actual.ChildCount);
        AssertEquals(desc + ": totCount", expectedTotalCount, actual.Value.IntValue);
        AssertTrue(actual.LabelValues.Length <= topN);

        for (int i = 0; i < expectedTopN; i++)
        {
            AssertEquals(desc + ": label[" + i + "]", JavaText.Format(expectedCounts[i].Key), actual.LabelValues[i].Label);
            AssertEquals(desc + ": counts[" + i + "]", expectedCounts[i].Value, actual.LabelValues[i].Value.IntValue);
        }
    }

    /// <summary>
    /// LUCENE-9964: Duplicate long values in a document field should only be counted once when using
    /// SortedNumericDocValuesFields
    /// </summary>
    public virtual void TestDuplicateLongValues()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);

        Document doc = new Document();
        // these two values are not unique in a document
        doc.Add(new SortedNumericDocValuesField("field", 42));
        doc.Add(new SortedNumericDocValuesField("field", 42));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedNumericDocValuesField("field", 43));
        doc.Add(new SortedNumericDocValuesField("field", 43));
        w.AddDocument(doc);

        IndexReader r = w.GetReader();
        w.Dispose();
        LongValueFacetCounts facetCounts = new LongValueFacetCounts("field", r);

        FacetResult fr = facetCounts.AllChildrenSortByValue;
        foreach (LabelAndValue labelAndValue in fr.LabelValues)
        {
            if (Asserts.Enabled && !labelAndValue.Value.Equals((Number)1))
                throw new InvalidOperationException("labelAndValue.Value.Equals(1)");
        }

        AssertFacetResult(facetCounts.GetAllChildren("field"), "field", new string[0], 2, 2, new LabelAndValue("42", 1), new LabelAndValue("43", 1));

        r.Dispose();
        dir.Dispose();
    }
}
