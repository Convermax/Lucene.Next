using System.Globalization;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Util;
using Lucene.Util.Mutable;

namespace Lucene.Search.Grouping;

public class TestDistinctValuesCollector : AbstractGroupingTestCase
{
    private static readonly string GroupField = "author";
    private static readonly string CountField = "publisher";

    public virtual void TestSimple()
    {
        Random random = Random();
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(random));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(random, dir, config);
        Document doc = new Document();
        AddField(doc, GroupField, "1");
        AddField(doc, CountField, "1");
        doc.Add(new TextField("content", "random text", Field.Store.No));
        doc.Add(new StringField("id", "1", Field.Store.No));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        AddField(doc, GroupField, "1");
        AddField(doc, CountField, "1");
        doc.Add(new TextField("content", "some more random text blob", Field.Store.No));
        doc.Add(new StringField("id", "2", Field.Store.No));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        AddField(doc, GroupField, "1");
        AddField(doc, CountField, "2");
        doc.Add(new TextField("content", "some more random textual data", Field.Store.No));
        doc.Add(new StringField("id", "3", Field.Store.No));
        w.AddDocument(doc);
        w.Commit(); // To ensure a second segment

        // 3 -- no count field
        doc = new Document();
        AddField(doc, GroupField, "2");
        doc.Add(new TextField("content", "some random text", Field.Store.No));
        doc.Add(new StringField("id", "4", Field.Store.No));
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddField(doc, GroupField, "3");
        AddField(doc, CountField, "1");
        doc.Add(new TextField("content", "some more random text", Field.Store.No));
        doc.Add(new StringField("id", "5", Field.Store.No));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        AddField(doc, GroupField, "3");
        AddField(doc, CountField, "1");
        doc.Add(new TextField("content", "random blob", Field.Store.No));
        doc.Add(new StringField("id", "6", Field.Store.No));
        w.AddDocument(doc);

        // 6 -- no author field
        doc = new Document();
        doc.Add(new TextField("content", "random word stuck in alot of other text", Field.Store.No));
        AddField(doc, CountField, "1");
        doc.Add(new StringField("id", "6", Field.Store.No));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = NewSearcher(w.GetReader());
        w.Dispose();

        bool useValueSource = random.NextBoolean();
        if (useValueSource)
        {
            RunSimple<MutableValue>(indexSearcher, () => new ValueSourceGroupSelector(new BytesRefFieldSource(GroupField), new Dictionary<object, object>()), () => new ValueSourceGroupSelector(new BytesRefFieldSource(CountField), new Dictionary<object, object>()));
        }
        else
        {
            RunSimple<BytesRef>(indexSearcher, () => new TermGroupSelector(GroupField), () => new TermGroupSelector(CountField));
        }

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private void RunSimple<T>(IndexSearcher indexSearcher, Func<GroupSelector<T>> groupSelectorFactory, Func<GroupSelector<T>> valueSelectorFactory) where T : IComparable<T>
    {
        NullComparator<T> nullComparator = new NullComparator<T>();
        IComparer<DistinctValuesCollector<T, T>.GroupCount> cmp = Comparer<DistinctValuesCollector<T, T>.GroupCount>.Create((groupCount1, groupCount2) =>
        {
            if (groupCount1.GroupValue == null)
            {
                if (groupCount2.GroupValue == null)
                {
                    return 0;
                }

                return -1;
            }
            else if (groupCount2.GroupValue == null)
            {
                return 1;
            }
            else
            {
                return groupCount1.GroupValue.CompareTo(groupCount2.GroupValue);
            }
        });

        // === Search for content:random
        ICollection<SearchGroup<T>> searchGroups = indexSearcher.Search(new TermQuery(new Term("content", "random")), new FirstPassGroupingCollectorManager<T>(groupSelectorFactory, new Sort(), 0, 10));
        IList<DistinctValuesCollector<T, T>.GroupCount> gcs = indexSearcher.Search(new TermQuery(new Term("content", "random")), new DistinctValuesCollectorManager<T, T>(groupSelectorFactory, searchGroups, valueSelectorFactory));
        Collections.Sort(gcs, cmp);
        AssertEquals(4, gcs.Count);

        CompareNull(gcs[0].GroupValue);
        IList<T> countValues = new List<T>(gcs[0].UniqueValues);
        AssertEquals(1, countValues.Count);
        Compare("1", countValues[0]);

        Compare("1", gcs[1].GroupValue);
        countValues = new List<T>(gcs[1].UniqueValues);
        Collections.Sort(countValues, nullComparator);
        AssertEquals(2, countValues.Count);
        Compare("1", countValues[0]);
        Compare("2", countValues[1]);

        Compare("2", gcs[2].GroupValue);
        countValues = new List<T>(gcs[2].UniqueValues);
        AssertEquals(1, countValues.Count);
        CompareNull(countValues[0]);

        Compare("3", gcs[3].GroupValue);
        countValues = new List<T>(gcs[3].UniqueValues);
        AssertEquals(1, countValues.Count);
        Compare("1", countValues[0]);

        // === Search for content:some
        searchGroups = indexSearcher.Search(new TermQuery(new Term("content", "some")), new FirstPassGroupingCollectorManager<T>(groupSelectorFactory, new Sort(), 0, 10));
        gcs = indexSearcher.Search(new TermQuery(new Term("content", "some")), new DistinctValuesCollectorManager<T, T>(groupSelectorFactory, searchGroups, valueSelectorFactory));
        Collections.Sort(gcs, cmp);
        AssertEquals(3, gcs.Count);

        Compare("1", gcs[0].GroupValue);
        countValues = new List<T>(gcs[0].UniqueValues);
        AssertEquals(2, countValues.Count);
        Collections.Sort(countValues, nullComparator);
        Compare("1", countValues[0]);
        Compare("2", countValues[1]);

        Compare("2", gcs[1].GroupValue);
        countValues = new List<T>(gcs[1].UniqueValues);
        AssertEquals(1, countValues.Count);
        CompareNull(countValues[0]);

        Compare("3", gcs[2].GroupValue);
        countValues = new List<T>(gcs[2].UniqueValues);
        AssertEquals(1, countValues.Count);
        Compare("1", countValues[0]);

        // === Search for content:blob
        searchGroups = indexSearcher.Search(new TermQuery(new Term("content", "blob")), new FirstPassGroupingCollectorManager<T>(groupSelectorFactory, new Sort(), 0, 10));
        gcs = indexSearcher.Search(new TermQuery(new Term("content", "blob")), new DistinctValuesCollectorManager<T, T>(groupSelectorFactory, searchGroups, valueSelectorFactory));
        Collections.Sort(gcs, cmp);
        AssertEquals(2, gcs.Count);

        Compare("1", gcs[0].GroupValue);
        countValues = new List<T>(gcs[0].UniqueValues);
        // B/c the only one document matched with blob inside the author 1 group
        AssertEquals(1, countValues.Count);
        Compare("1", countValues[0]);

        Compare("3", gcs[1].GroupValue);
        countValues = new List<T>(gcs[1].UniqueValues);
        AssertEquals(1, countValues.Count);
        Compare("1", countValues[0]);
    }

    public virtual void TestRandom()
    {
        Random random = Random();
        int numberOfRuns = AtLeast(1);
        for (int indexIter = 0; indexIter < numberOfRuns; indexIter++)
        {
            IndexContext context = CreateIndexContext();
            for (int searchIter = 0; searchIter < 100; searchIter++)
            {
                IndexSearcher searcher = NewSearcher(context.IndexReader);
                string term = context.ContentStrings[random.NextInt(context.ContentStrings.Length)];
                Sort groupSort = new Sort(new SortField("id", SortFieldType.String));
                int topN = 1 + random.NextInt(10);

                IList<DistinctValuesCollector<BytesRef, BytesRef>.GroupCount> expectedResult = CreateExpectedResult(context, term, groupSort, topN);

                bool useValueSource = random.NextBoolean();
                if (useValueSource)
                {
                    RunRandom<MutableValue>(indexIter, searchIter, useValueSource, term, searcher, groupSort, topN, expectedResult, () => new ValueSourceGroupSelector(new BytesRefFieldSource(GroupField), new Dictionary<object, object>()), () => new ValueSourceGroupSelector(new BytesRefFieldSource(CountField), new Dictionary<object, object>()));
                }
                else
                {
                    RunRandom<BytesRef>(indexIter, searchIter, useValueSource, term, searcher, groupSort, topN, expectedResult, () => new TermGroupSelector(GroupField), () => new TermGroupSelector(CountField));
                }
            }

            context.IndexReader.Dispose();
            context.Directory.Dispose();
        }
    }

    private void RunRandom<T>(int indexIter, int searchIter, bool useValueSource, string term, IndexSearcher searcher, Sort groupSort, int topN, IList<DistinctValuesCollector<BytesRef, BytesRef>.GroupCount> expectedResult, Func<GroupSelector<T>> groupSelectorFactory, Func<GroupSelector<T>> valueSelectorFactory) where T : IComparable<T>
    {
        NullComparator<BytesRef> expectedCmp = new NullComparator<BytesRef>();
        NullComparator<T> actualCmp = new NullComparator<T>();
        ICollection<SearchGroup<T>> searchGroups = searcher.Search(new TermQuery(new Term("content", term)), new FirstPassGroupingCollectorManager<T>(groupSelectorFactory, groupSort, 0, topN));

        if (searchGroups == null || searchGroups.IsEmpty())
        {
            AssertEquals(0, expectedResult.Count);
            return;
        }

        IList<DistinctValuesCollector<T, T>.GroupCount> actualResult = searcher.Search(new TermQuery(new Term("content", term)), new DistinctValuesCollectorManager<T, T>(groupSelectorFactory, searchGroups, valueSelectorFactory));

        if (Verbose)
        {
            JavaSystem.Out.Println("Index iter=" + indexIter);
            JavaSystem.Out.Println("Search iter=" + searchIter);
            JavaSystem.Out.Println("useValueSource=" + JavaText.Format(useValueSource));
            JavaSystem.Out.Println("Search term=" + term);
            JavaSystem.Out.Println("1st pass groups=" + searchGroups);
            JavaSystem.Out.Println("Expected:");
            PrintGroups(expectedResult);
            JavaSystem.Out.Println("Actual:");
            PrintGroups(actualResult);
        }

        AssertEquals(expectedResult.Count, actualResult.Count);
        for (int i = 0; i < expectedResult.Count; i++)
        {
            DistinctValuesCollector<BytesRef, BytesRef>.GroupCount expected = expectedResult[i];
            DistinctValuesCollector<T, T>.GroupCount actual = actualResult[i];
            AssertValues(expected.GroupValue, actual.GroupValue);
            AssertEquals(expected.UniqueValues.Count, actual.UniqueValues.Count);
            IList<BytesRef> expectedUniqueValues = new List<BytesRef>(expected.UniqueValues);
            Collections.Sort(expectedUniqueValues, expectedCmp);
            IList<T> actualUniqueValues = new List<T>(actual.UniqueValues);
            Collections.Sort(actualUniqueValues, actualCmp);
            for (int j = 0; j < expectedUniqueValues.Count; j++)
            {
                AssertValues(expectedUniqueValues[j], actualUniqueValues[j]);
            }
        }
    }

    private void PrintGroups<T>(IList<DistinctValuesCollector<T, T>.GroupCount> results)
    {
        for (int i = 0; i < results.Count; i++)
        {
            DistinctValuesCollector<T, T>.GroupCount group = results[i];
            object gv = group.GroupValue;
            if (gv is BytesRef)
            {
                JavaSystem.Out.Println(i + ": groupValue=" + ((BytesRef)gv).Utf8ToString());
            }
            else
            {
                JavaSystem.Out.Println(i + ": groupValue=" + gv);
            }

            foreach (object o in group.UniqueValues)
            {
                if (o is BytesRef)
                {
                    JavaSystem.Out.Println("  " + ((BytesRef)o).Utf8ToString());
                }
                else
                {
                    JavaSystem.Out.Println("  " + o);
                }
            }
        }
    }

    private void AssertValues(object expected, object actual)
    {
        if (expected == null)
        {
            CompareNull(actual);
        }
        else
        {
            Compare(((BytesRef)expected).Utf8ToString(), actual);
        }
    }

    private void Compare(string expected, object groupValue)
    {
        if (typeof(BytesRef).IsAssignableFrom(groupValue.GetType()))
        {
            AssertEquals(expected, ((BytesRef)groupValue).Utf8ToString());
        }
        else if (typeof(double).IsAssignableFrom(groupValue.GetType()))
        {
            AssertEquals(double.Parse(expected, CultureInfo.InvariantCulture), groupValue);
        }
        else if (typeof(long).IsAssignableFrom(groupValue.GetType()))
        {
            AssertEquals(long.Parse(expected, CultureInfo.InvariantCulture), groupValue);
        }
        else if (typeof(MutableValue).IsAssignableFrom(groupValue.GetType()))
        {
            MutableValueStr mutableValue = new MutableValueStr();
            mutableValue.Value.CopyChars(expected);
            AssertEquals(mutableValue, groupValue);
        }
        else
        {
            Fail();
        }
    }

    private void CompareNull(object groupValue)
    {
        if (groupValue == null)
        {
            return; // term based impl...
        }
        // DV based impls..
        if (typeof(BytesRef).IsAssignableFrom(groupValue.GetType()))
        {
            AssertEquals("", ((BytesRef)groupValue).Utf8ToString());
        }
        else if (typeof(double).IsAssignableFrom(groupValue.GetType()))
        {
            AssertEquals(0.0D, groupValue);
        }
        else if (typeof(long).IsAssignableFrom(groupValue.GetType()))
        {
            AssertEquals(0L, groupValue);
            // Function based impl
        }
        else if (typeof(MutableValue).IsAssignableFrom(groupValue.GetType()))
        {
            AssertFalse(((MutableValue)groupValue).Exists);
        }
        else
        {
            Fail();
        }
    }

    private void AddField(Document doc, string field, string value)
    {
        doc.Add(new SortedDocValuesField(field, new BytesRef(value)));
    }

    private IList<DistinctValuesCollector<BytesRef, BytesRef>.GroupCount> CreateExpectedResult(IndexContext context, string term, Sort groupSort, int topN)
    {
        IList<DistinctValuesCollector<BytesRef, BytesRef>.GroupCount> result = new List<DistinctValuesCollector<BytesRef, BytesRef>.GroupCount>();
        Dictionary<NullableKey<string>, HashSet<string>> groupCounts = context.SearchTermToGroupCounts.GetValueOrDefault(term);
        int i = 0;
        foreach (NullableKey<string> group in groupCounts.Keys)
        {
            if (topN <= i++)
            {
                break;
            }

            HashSet<BytesRef> uniqueValues = new HashSet<BytesRef>();
            foreach (string val in groupCounts[group])
            {
                uniqueValues.Add(val != null ? new BytesRef(val) : null);
            }

            result.Add(new DistinctValuesCollector<BytesRef, BytesRef>.GroupCount(group.Value != null ? new BytesRef(group.Value) : null, uniqueValues));
        }

        return result;
    }

    private IndexContext CreateIndexContext()
    {
        Random random = Random();

        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(random));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(random, dir, config);

        int numDocs = 86 + random.NextInt(1087) * RandomMultiplier;
        string[] groupValues = new string[numDocs / 5];
        string[] countValues = new string[numDocs / 10];
        for (int i = 0; i < groupValues.Length; i++)
        {
            groupValues[i] = GenerateRandomNonEmptyString();
        }

        for (int i = 0; i < countValues.Length; i++)
        {
            countValues[i] = GenerateRandomNonEmptyString();
        }

        IList<string> contentStrings = new List<string>();
        Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>> searchTermToGroupCounts = new Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>>();
        for (int i = 1; i <= numDocs; i++)
        {
            string groupValue = random.NextInt(23) == 14 ? null : groupValues[random.NextInt(groupValues.Length)];
            string countValue = random.NextInt(21) == 13 ? null : countValues[random.NextInt(countValues.Length)];
            string content = "random" + random.NextInt(numDocs / 20);
            if (!searchTermToGroupCounts.TryGetValue(content, out Dictionary<NullableKey<string>, HashSet<string>> groupToCounts))
            {
                // Groups sort always DOCID asc...
                searchTermToGroupCounts[content] = groupToCounts = new Dictionary<NullableKey<string>, HashSet<string>>();
                contentStrings.Add(content);
            }

            if (!groupToCounts.TryGetValue(groupValue, out HashSet<string> countsVals))
            {
                groupToCounts[groupValue] = countsVals = new HashSet<string>();
            }

            countsVals.Add(countValue);

            Document doc = new Document();
            doc.Add(new StringField("id", string.Format(Locale.Root, "{0:D9}", i), Field.Store.Yes));
            doc.Add(new SortedDocValuesField("id", new BytesRef(string.Format(Locale.Root, "{0:D9}", i))));
            if (groupValue != null)
            {
                AddField(doc, GroupField, groupValue);
            }

            if (countValue != null)
            {
                AddField(doc, CountField, countValue);
            }

            doc.Add(new TextField("content", content, Field.Store.Yes));
            w.AddDocument(doc);
        }

        DirectoryReader reader = w.GetReader();
        if (Verbose)
        {
            for (int docID = 0; docID < reader.MaxDoc; docID++)
            {
                Document doc = reader.GetStoredFields().GetDocument(docID);
                JavaSystem.Out.Println("docID=" + docID + " id=" + doc.Get("id") + " content=" + doc.Get("content") + " author=" + doc.Get("author") + " publisher=" + doc.Get("publisher"));
            }
        }

        w.Dispose();
        return new IndexContext(dir, reader, searchTermToGroupCounts, contentStrings.ToArray());
    }

    private record IndexContext(Directory Directory, DirectoryReader IndexReader, Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>> SearchTermToGroupCounts, string[] ContentStrings)
    {
    }

    private class NullComparator<T> : IComparer<T> where T : IComparable<T>
    {
        public virtual int Compare(T a, T b)
        {
            if (ReferenceEquals(a, b))
            {
                return 0;
            }
            else if (a == null)
            {
                return -1;
            }
            else if (b == null)
            {
                return 1;
            }
            else
            {
                return a.CompareTo(b);
            }
        }
    }
}
