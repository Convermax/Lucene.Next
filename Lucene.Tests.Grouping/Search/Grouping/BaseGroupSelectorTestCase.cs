using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Util;

namespace Lucene.Search.Grouping;

public abstract class BaseGroupSelectorTestCase<T> : AbstractGroupingTestCase
{
    protected abstract void AddGroupField(Document document, int id);

    protected abstract GroupSelector<T> GroupSelector { get; }

    protected abstract Query FilterQuery(T groupValue);

    public virtual void TestSortByRelevance()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);

        string[] query = new string[] { "foo", "bar", "baz" };
        Query topLevel = new TermQuery(new Term("text", query[Random().NextInt(query.Length)]));

        IndexSearcher searcher = shard.IndexSearcher;
        GroupingSearch grouper = new GroupingSearch(() => GroupSelector);
        grouper.SetGroupDocsLimit(10);
        TopGroups<T> topGroups = grouper.Search<T>(searcher, topLevel, 0, 5);
        TopDocs topDoc = searcher.Search(topLevel, 1);
        for (int i = 0; i < topGroups.Groups.Length; i++)
        {
            // Each group should have a result set equal to that returned by the top-level query,
            // filtered by the group value.
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(FilterQuery(topGroups.Groups[i].GroupValue), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 10);
            AssertScoresEquals(topGroups.Groups[i].ScoreDocs, td.ScoreDocs);
            if (i == 0)
            {
                AssertEquals(td.ScoreDocs[0].Score, topDoc.ScoreDocs[0].Score, 0);
            }
        }

        shard.Dispose();
    }

    public virtual void TestSortGroups()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        string[] query = new string[] { "foo", "bar", "baz" };
        Query topLevel = new TermQuery(new Term("text", query[Random().NextInt(query.Length)]));

        GroupingSearch grouper = new GroupingSearch(() => GroupSelector);
        grouper.SetGroupDocsLimit(10);
        Sort sort = new Sort(new SortField("sort1", SortFieldType.String), new SortField("sort2", SortFieldType.Long));
        grouper.SetGroupSort(sort);
        TopGroups<T> topGroups = grouper.Search<T>(searcher, topLevel, 0, 5);
        TopDocs topDoc = searcher.Search(topLevel, 1, sort);
        for (int i = 0; i < topGroups.Groups.Length; i++)
        {
            // We're sorting the groups by a defined Sort, but each group itself should be ordered
            // by doc relevance, and should be equal to the results of a top-level query filtered
            // by the group value
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(FilterQuery(topGroups.Groups[i].GroupValue), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 10);
            AssertScoresEquals(topGroups.Groups[i].ScoreDocs, td.ScoreDocs);
            // The top group should have sort values equal to the sort values of the top doc of
            // a top-level search sorted by the same Sort; subsequent groups should have sort values
            // that compare lower than their predecessor.
            if (i > 0)
            {
                AssertSortsBefore(topGroups.Groups[i - 1], topGroups.Groups[i]);
            }
            else
            {
                AssertArrayEquals(((FieldDoc)topDoc.ScoreDocs[0]).Fields, topGroups.Groups[0].GroupSortValues);
            }
        }

        shard.Dispose();
    }

    public virtual void TestSortWithinGroups()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        string[] query = new string[] { "foo", "bar", "baz" };
        Query topLevel = new TermQuery(new Term("text", query[Random().NextInt(query.Length)]));

        GroupingSearch grouper = new GroupingSearch(() => GroupSelector);
        grouper.SetGroupDocsLimit(10);
        Sort sort = new Sort(new SortField("sort1", SortFieldType.String), new SortField("sort2", SortFieldType.Long));
        grouper.SetSortWithinGroup(sort);

        TopGroups<T> topGroups = grouper.Search<T>(searcher, topLevel, 0, 5);
        TopDocs topDoc = searcher.Search(topLevel, 1);

        for (int i = 0; i < topGroups.Groups.Length; i++)
        {
            // Check top-level ordering by score: first group's maxScore should be equal to the
            // top score returned by a simple search with no grouping; subsequent groups should
            // all have equal or lower maxScores
            if (i == 0)
            {
                AssertEquals(topDoc.ScoreDocs[0].Score, topGroups.Groups[0].MaxScore, 0);
            }
            else
            {
                AssertTrue(topGroups.Groups[i].MaxScore <= topGroups.Groups[i - 1].MaxScore);
            }
            // Groups themselves are ordered by a defined Sort, and each should give the same result as
            // the top-level query, filtered by the group value, with the same Sort
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(FilterQuery(topGroups.Groups[i].GroupValue), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 10, sort);
            AssertScoresEquals(td.ScoreDocs, topGroups.Groups[i].ScoreDocs);
        }

        shard.Dispose();
    }

    public virtual void TestGroupHeads()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        string[] query = new string[] { "foo", "bar", "baz" };
        Query topLevel = new TermQuery(new Term("text", query[Random().NextInt(query.Length)]));

        GroupingSearch grouping = new GroupingSearch(() => GroupSelector);
        grouping.SetAllGroups(true);
        grouping.SetAllGroupHeads(true);

        grouping.Search<T>(searcher, topLevel, 0, 1);
        ICollection<T> matchingGroups = grouping.GetAllMatchingGroups<T>();

        // The number of hits from the top-level query should equal the sum of
        // the number of hits from the query filtered by each group value in turn
        int totalHits = searcher.Count(topLevel);
        int groupHits = 0;
        foreach (T groupValue in matchingGroups)
        {
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(FilterQuery(groupValue), Occur.Filter).Build();
            groupHits += searcher.Count(filtered);
        }

        AssertEquals(totalHits, groupHits);

        IBits groupHeads = grouping.AllGroupHeads;
        int cardinality = 0;
        for (int i = 0; i < groupHeads.Length; i++)
        {
            if (groupHeads.Get(i))
            {
                cardinality++;
            }
        }

        AssertEquals(matchingGroups.Count, cardinality); // We should have one set bit per matching group

        // Each group head should correspond to the topdoc of a search filtered by
        // that group
        foreach (T groupValue in matchingGroups)
        {
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(FilterQuery(groupValue), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 1);
            AssertTrue(groupHeads.Get(td.ScoreDocs[0].Doc));
        }

        shard.Dispose();
    }

    public virtual void TestGroupHeadsWithSort()
    {
        Shard shard = new Shard();
        IndexRandomDocs(shard.writer);
        IndexSearcher searcher = shard.IndexSearcher;

        string[] query = new string[] { "foo", "bar", "baz" };
        Query topLevel = new TermQuery(new Term("text", query[Random().NextInt(query.Length)]));

        Sort sort = new Sort(new SortField("sort1", SortFieldType.String), new SortField("sort2", SortFieldType.Long));
        GroupingSearch grouping = new GroupingSearch(() => GroupSelector);
        grouping.SetAllGroups(true);
        grouping.SetAllGroupHeads(true);
        grouping.SetSortWithinGroup(sort);

        grouping.Search<T>(searcher, topLevel, 0, 1);
        ICollection<T> matchingGroups = grouping.GetAllMatchingGroups<T>();

        IBits groupHeads = grouping.AllGroupHeads;
        int cardinality = 0;
        for (int i = 0; i < groupHeads.Length; i++)
        {
            if (groupHeads.Get(i))
            {
                cardinality++;
            }
        }

        AssertEquals(matchingGroups.Count, cardinality); // We should have one set bit per matching group

        // Each group head should correspond to the topdoc of a search filtered by
        // that group using the same within-group sort
        foreach (T groupValue in matchingGroups)
        {
            Query filtered = new BooleanQuery.Builder().Add(topLevel, Occur.Must).Add(FilterQuery(groupValue), Occur.Filter).Build();
            TopDocs td = searcher.Search(filtered, 1, sort);
            AssertTrue(groupHeads.Get(td.ScoreDocs[0].Doc));
        }

        shard.Dispose();
    }

    public virtual void TestShardedGrouping()
    {
        Shard control = new Shard();

        int shardCount = Random().NextInt(3) + 2; // between 2 and 4 shards
        Shard[] shards = new Shard[shardCount];
        for (int i = 0; i < shardCount; i++)
        {
            shards[i] = new Shard();
        }

        string[] texts = new string[] { "foo", "bar", "bar baz", "foo foo bar" };

        // Create a bunch of random documents, and index them - once into the control index,
        // and once into a randomly picked shard.
        int numDocs = AtLeast(200);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(new TextField("name", JavaText.Format(i), Field.Store.Yes));
            doc.Add(new TextField("text", texts[Random().NextInt(texts.Length)], Field.Store.No));
            doc.Add(new SortedDocValuesField("sort1", new BytesRef("sort" + Random().NextInt(4))));
            doc.Add(new NumericDocValuesField("sort2", Random().NextLong()));
            AddGroupField(doc, i);
            control.writer.AddDocument(doc);
            int shard = Random().NextInt(shardCount);
            shards[shard].writer.AddDocument(doc);
        }

        string[] query = new string[] { "foo", "bar", "baz" };
        Query topLevel = new TermQuery(new Term("text", query[Random().NextInt(query.Length)]));

        Sort sort = new Sort(new SortField("sort1", SortFieldType.String), new SortField("sort2", SortFieldType.Long));

        // A grouped query run in two phases against the control should give us the same
        // result as the query run against shards and merged back together after each phase.
        FirstPassGroupingCollectorManager<T> firstPassGroupingCollectorManager = new FirstPassGroupingCollectorManager<T>(() => GroupSelector, sort, 0, 5);
        ICollection<SearchGroup<T>> singletonGroups = control.IndexSearcher.Search(topLevel, firstPassGroupingCollectorManager);

        IList<ICollection<SearchGroup<T>>> shardGroups = new List<ICollection<SearchGroup<T>>>();
        foreach (Shard shard in shards)
        {
            FirstPassGroupingCollectorManager<T> fcm = new FirstPassGroupingCollectorManager<T>(() => GroupSelector, sort, 0, 5);
            ICollection<SearchGroup<T>> topGroups = shard.IndexSearcher.Search(topLevel, fcm);
            shardGroups.Add(topGroups);
        }

        ICollection<SearchGroup<T>> mergedGroups = SearchGroup<T>.Merge(shardGroups, 0, 5, sort);
        AssertEquals(singletonGroups, mergedGroups);
        int withinGroupOffset = Random().NextInt(numDocs);
        TopGroupsCollectorManager<T> topGroupsCollectorManager = new TopGroupsCollectorManager<T>(() => GroupSelector, singletonGroups, sort, Sort.Relevance, withinGroupOffset, 5, true);
        TopGroups<T> singletonTopGroups = control.IndexSearcher.Search(topLevel, topGroupsCollectorManager);

        IList<TopGroups<T>> shardTopGroups = new List<TopGroups<T>>(shards.Length);
        foreach (Shard shard in shards)
        {
            TopGroupsCollectorManager<T> scm = new TopGroupsCollectorManager<T>(() => GroupSelector, mergedGroups, sort, Sort.Relevance, 0, withinGroupOffset + 5, true);
            shardTopGroups.Add(shard.IndexSearcher.Search(topLevel, scm));
        }

        TopGroups<T> mergedTopGroups = TopGroups<T>.Merge(shardTopGroups, sort, Sort.Relevance, withinGroupOffset, 5, TopGroups<T>.ScoreMergeMode.None);
        AssertNotNull(mergedTopGroups);

        AssertEquals(singletonTopGroups.TotalGroupedHitCount, mergedTopGroups.TotalGroupedHitCount);
        AssertEquals(singletonTopGroups.TotalHitCount, mergedTopGroups.TotalHitCount);
        AssertEquals(singletonTopGroups.TotalGroupCount, mergedTopGroups.TotalGroupCount);
        AssertEquals(singletonTopGroups.Groups.Length, mergedTopGroups.Groups.Length);
        for (int i = 0; i < singletonTopGroups.Groups.Length; i++)
        {
            AssertEquals(singletonTopGroups.Groups[i].GroupValue, mergedTopGroups.Groups[i].GroupValue);
            AssertEquals(singletonTopGroups.Groups[i].ScoreDocs.Length, mergedTopGroups.Groups[i].ScoreDocs.Length);
        }

        control.Dispose();
        foreach (Shard shard in shards)
        {
            shard.Dispose();
        }
    }

    private void IndexRandomDocs(RandomIndexWriter w)
    {
        string[] texts = new string[] { "foo", "bar", "bar baz", "foo foo bar" };

        int numDocs = AtLeast(200);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(new TextField("name", JavaText.Format(i), Field.Store.Yes));
            doc.Add(new TextField("text", texts[Random().NextInt(texts.Length)], Field.Store.No));
            doc.Add(new SortedDocValuesField("sort1", new BytesRef("sort" + Random().NextInt(4))));
            doc.Add(new NumericDocValuesField("sort2", Random().NextLong()));
            AddGroupField(doc, i);
            w.AddDocument(doc);
        }
    }

    public virtual void TestIgnoreDocsWithoutGroupField()
    {
        Shard shard = new Shard();

        // Add documents with group field
        Document doc = new Document();
        doc.Add(new TextField("text", "foo", Field.Store.No));
        AddGroupField(doc, 1);
        shard.writer.AddDocument(doc);

        doc = new Document();
        doc.Add(new TextField("text", "foo", Field.Store.No));
        AddGroupField(doc, 2);
        shard.writer.AddDocument(doc);

        // Add document without group field
        doc = new Document();
        doc.Add(new TextField("text", "foo", Field.Store.No));
        shard.writer.AddDocument(doc);

        IndexSearcher searcher = shard.IndexSearcher;
        Query query = new TermQuery(new Term("text", "foo"));

        // Test default behavior (include null group)
        GroupingSearch grouping1 = new GroupingSearch(() => GroupSelector);
        TopGroups<T> groups1 = grouping1.Search<T>(searcher, query, 0, 10);
        int defaultGroupCount = groups1.Groups.Length;

        // Test ignoring docs without group field
        GroupingSearch grouping2 = new GroupingSearch(() => GroupSelector);
        grouping2.SetIgnoreDocsWithoutGroupField(true);
        TopGroups<T> groups2 = grouping2.Search<T>(searcher, query, 0, 10);
        int ignoreGroupCount = groups2.Groups.Length;

        AssertTrue("Expected ignoreGroupCount <= defaultGroupCount, got " + ignoreGroupCount + " vs " + defaultGroupCount, ignoreGroupCount <= defaultGroupCount);

        shard.Dispose();
    }

    private void AssertScoresEquals(ScoreDoc[] expected, ScoreDoc[] actual)
    {
        AssertEquals(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(expected[i].Score, actual[i].Score, 0);
        }
    }

    private void AssertSortsBefore(GroupDocs<T> first, GroupDocs<T> second)
    {
        object[] groupSortValues = second.GroupSortValues;
        object[] prevSortValues = first.GroupSortValues;
        AssertTrue(((BytesRef)prevSortValues[0]).CompareTo((BytesRef)groupSortValues[0]) <= 0);
        if (prevSortValues[0].Equals(groupSortValues[0]))
        {
            AssertTrue((long)prevSortValues[1] <= (long)groupSortValues[1]);
        }
    }
}
