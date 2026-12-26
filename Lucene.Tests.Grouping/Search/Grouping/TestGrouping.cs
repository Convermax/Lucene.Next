using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Mutable;

namespace Lucene.Search.Grouping;

// Basic functionality is covered by testBasic() (relevance sort, null groups)
// Random testing covers various scenarios in testRandom()
public class TestGrouping : LuceneTestCase
{
    public virtual void TestBasic()
    {
        string groupField = "author";

        FieldType customType = new FieldType();
        customType.IsStored = true;

        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);
        // 0
        Document doc = new Document();
        AddGroupField(doc, groupField, "author1");
        doc.Add(new TextField("content", "random text", Field.Store.Yes));
        doc.Add(new Field("id", "1", customType));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        AddGroupField(doc, groupField, "author1");
        doc.Add(new TextField("content", "some more random text", Field.Store.Yes));
        doc.Add(new Field("id", "2", customType));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        AddGroupField(doc, groupField, "author1");
        doc.Add(new TextField("content", "some more random textual data", Field.Store.Yes));
        doc.Add(new Field("id", "3", customType));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        AddGroupField(doc, groupField, "author2");
        doc.Add(new TextField("content", "some random text", Field.Store.Yes));
        doc.Add(new Field("id", "4", customType));
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddGroupField(doc, groupField, "author3");
        doc.Add(new TextField("content", "some more random text", Field.Store.Yes));
        doc.Add(new Field("id", "5", customType));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        AddGroupField(doc, groupField, "author3");
        doc.Add(new TextField("content", "random", Field.Store.Yes));
        doc.Add(new Field("id", "6", customType));
        w.AddDocument(doc);

        // 6 -- no author field
        doc = new Document();
        doc.Add(new TextField("content", "random word stuck in alot of other text", Field.Store.Yes));
        doc.Add(new Field("id", "6", customType));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = NewSearcher(w.GetReader());
        // This test relies on the fact that longer fields produce lower scores
        indexSearcher.Similarity = new BM25Similarity();
        w.Dispose();
        Sort groupSort = Sort.Relevance;

        // TermGroupSelector or ValueSourceGroupSelector
        bool isTermGroupSelector = Random().NextBoolean();
        ICollectorManager<ICollector, object> firstPassGroupingCollectorManager = CreateFirstPassCollectorManager(isTermGroupSelector, groupField, groupSort, 0, 10);
        object topGroups = indexSearcher.Search(new TermQuery(new Term("content", "random")), firstPassGroupingCollectorManager);
        ICollectorManager<ICollector, object> topGroupsCollectorManager = CreateSecondPassCollectorManager(isTermGroupSelector, groupField, ToByteRefSearchGroups(topGroups), groupSort, Sort.Relevance, 0, 5, true);
        object rawGroups = indexSearcher.Search(new TermQuery(new Term("content", "random")), topGroupsCollectorManager);
        if (rawGroups is TopGroups<BytesRef> brGroups)
        {
            AssertBasicGroups(brGroups);
        }
        else
        {
            AssertBasicGroups((TopGroups<MutableValue>)rawGroups);
        }

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private void AssertBasicGroups<T>(TopGroups<T> groups)
    {
        AssertFalse(float.IsNaN(groups.MaxScore));

        AssertEquals(7, groups.TotalHitCount);
        AssertEquals(7, groups.TotalGroupedHitCount);
        AssertEquals(4, groups.Groups.Length);

        // relevance order: 5, 0, 3, 4, 1, 2, 6

        // the later a document is added the higher this docId
        // value
        GroupDocs<T> group = groups.Groups[0];
        CompareGroupValue("author3", group);
        AssertEquals(2, group.ScoreDocs.Length);
        AssertEquals(5, group.ScoreDocs[0].Doc);
        AssertEquals(4, group.ScoreDocs[1].Doc);
        AssertTrue(group.ScoreDocs[0].Score > group.ScoreDocs[1].Score);

        group = groups.Groups[1];
        CompareGroupValue("author1", group);
        AssertEquals(3, group.ScoreDocs.Length);
        AssertEquals(0, group.ScoreDocs[0].Doc);
        AssertEquals(1, group.ScoreDocs[1].Doc);
        AssertEquals(2, group.ScoreDocs[2].Doc);
        AssertTrue(group.ScoreDocs[0].Score >= group.ScoreDocs[1].Score);
        AssertTrue(group.ScoreDocs[1].Score >= group.ScoreDocs[2].Score);

        group = groups.Groups[2];
        CompareGroupValue("author2", group);
        AssertEquals(1, group.ScoreDocs.Length);
        AssertEquals(3, group.ScoreDocs[0].Doc);

        group = groups.Groups[3];
        CompareGroupValue(null, group);
        AssertEquals(1, group.ScoreDocs.Length);
        AssertEquals(6, group.ScoreDocs[0].Doc);
    }

    public virtual void TestIgnoreDocsWithoutGroupField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));

        string groupField = "group";
        // Add documents with group field
        Document doc = new Document();
        AddGroupField(doc, groupField, "group1");
        // doc.add(new SortedDocValuesField("group", new BytesRef("group1")));
        doc.Add(new TextField("content", "test", Field.Store.Yes));
        w.AddDocument(doc);

        doc = new Document();
        AddGroupField(doc, groupField, "group2");
        doc.Add(new TextField("content", "test", Field.Store.Yes));
        w.AddDocument(doc);

        // Add document without group field
        doc = new Document();
        doc.Add(new TextField("content", "test", Field.Store.Yes));
        w.AddDocument(doc);

        DirectoryReader reader = w.GetReader();
        w.Dispose();

        IndexSearcher searcher = NewSearcher(reader);

        // Test default behavior (include null group)
        FirstPassGroupingCollectorManager<BytesRef> firstPassGroupingCollectorManager1 = new FirstPassGroupingCollectorManager<BytesRef>(() => new TermGroupSelector(groupField), Sort.Relevance, 0, 10);
        ICollection<SearchGroup<BytesRef>> groups1 = searcher.Search(MatchAllDocsQuery.Instance, firstPassGroupingCollectorManager1);

        AssertEquals(3, groups1.Count); // Should include null group

        // Test ignoring docs without group field
        FirstPassGroupingCollectorManager<BytesRef> firstPassGroupingCollectorManager2 = new FirstPassGroupingCollectorManager<BytesRef>(() => new TermGroupSelector(groupField), Sort.Relevance, 0, 10, true);
        ICollection<SearchGroup<BytesRef>> groups2 = searcher.Search(MatchAllDocsQuery.Instance, firstPassGroupingCollectorManager2);

        AssertEquals(2, groups2.Count); // Should exclude null group

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestAllDocsWithoutGroupField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));

        // Add documents without group field
        for (int i = 0; i < 5; i++)
        {
            Document doc = new Document();
            doc.Add(new TextField("content", "test", Field.Store.Yes));
            w.AddDocument(doc);
        }

        DirectoryReader reader = w.GetReader();
        w.Dispose();

        IndexSearcher searcher = NewSearcher(reader);

        // Test ignoring docs without group field when all docs lack the field
        FirstPassGroupingCollectorManager<BytesRef> firstPassGroupingCollectorManager = new FirstPassGroupingCollectorManager<BytesRef>(() => new TermGroupSelector("group"), Sort.Relevance, 0, 10, true);
        ICollection<SearchGroup<BytesRef>> groups = searcher.Search(MatchAllDocsQuery.Instance, firstPassGroupingCollectorManager);

        AssertNotNull(groups);
        AssertTrue(groups.IsEmpty());

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFirstPassGroupingCollectorManagerConstructor()
    {
        ArgumentException e1 = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FirstPassGroupingCollectorManager<BytesRef>(() => new TermGroupSelector("group"), Sort.Relevance, -1, 10));
        AssertTrue(e1.GetMessage().Contains("groupOffset must be >= 0"));

        ArgumentException e2 = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new FirstPassGroupingCollectorManager<BytesRef>(() => new TermGroupSelector("group"), Sort.Relevance, 0, 0));
        AssertTrue(e2.GetMessage().Contains("topNGroups must be >= 1"));
    }

    public virtual void TestFirstPassGroupingCollectorManagerReduceEmptyResult()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        AddGroupField(doc, "author", "author1");
        doc.Add(new TextField("content", "random text", Field.Store.No));
        w.AddDocument(doc);

        DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);

        // query matches nothing — reduce should return empty, not null
        ICollectorManager<ICollector, object> manager = CreateFirstPassCollectorManager(Random().NextBoolean(), "author", Sort.Relevance, 0, 10);
        ICollection<SearchGroup<BytesRef>> result = ToByteRefSearchGroups(searcher.Search(new TermQuery(new Term("content", "nonexistent")), manager));
        AssertNotNull(result);
        AssertTrue(result.IsEmpty());

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSearchGroupMergeEmptyResult()
    {
        // Empty shard list must return an empty collection, not null
        ICollection<SearchGroup<BytesRef>> result = SearchGroup<BytesRef>.Merge(Collections.EmptyList<ICollection<SearchGroup<BytesRef>>>(), 0, 5, Sort.Relevance);
        AssertNotNull(result);
        AssertTrue(result.IsEmpty());

        // When offset skips past all groups the result must also be an empty collection, not null
        SearchGroup<BytesRef> group = new SearchGroup<BytesRef>();
        group.GroupValue = new BytesRef("a");
        group.SortValues = new object[] { 1.0F }; // Float value for Sort.RELEVANCE
        IList<ICollection<SearchGroup<BytesRef>>> shardGroups = Collections.SingletonList<ICollection<SearchGroup<BytesRef>>>(Collections.SingletonList(group));
        result = SearchGroup<BytesRef>.Merge(shardGroups, 10, 5, Sort.Relevance); // offset 10 > 1 group
        AssertNotNull(result);
        AssertTrue(result.IsEmpty());
    }

    private void AddGroupField(Document doc, string groupField, string value)
    {
        doc.Add(new SortedDocValuesField(groupField, new BytesRef(value)));
    }

    private static ICollectorManager<ICollector, object> WrapManager<TC, TR>(ICollectorManager<TC, TR> manager) where TC : ICollector
    {
        return new CollectorManagerAdapter<TC, TR>(manager);
    }

    private sealed class CollectorManagerAdapter<TC, TR>(ICollectorManager<TC, TR> inner) : ICollectorManager<ICollector, object> where TC : ICollector
    {
        public ICollector NewCollector() => inner.NewCollector();

        public object Reduce(ICollection<ICollector> collectors)
        {
            List<TC> typed = new List<TC>(collectors.Count);
            foreach (ICollector collector in collectors)
            {
                typed.Add((TC)collector);
            }

            return inner.Reduce(typed);
        }
    }

    private ICollectorManager<ICollector, object> CreateFirstPassCollectorManager(bool isTermGroupSelector, string groupField, Sort groupSort, int groupOffset, int topNGroups)
    {
        if (isTermGroupSelector)
        {
            return WrapManager(new FirstPassGroupingCollectorManager<BytesRef>(() => new TermGroupSelector(groupField), groupSort, groupOffset, topNGroups));
        }
        else
        {
            ValueSource vs = new BytesRefFieldSource(groupField);
            return WrapManager(new FirstPassGroupingCollectorManager<MutableValue>(() => new ValueSourceGroupSelector(vs, new Dictionary<object, object>()), groupSort, groupOffset, topNGroups));
        }
    }

    // Basically converts searchGroups from MutableValue to BytesRef if grouping by ValueSource
    private ICollectorManager<ICollector, object> CreateSecondPassCollectorManager(bool isTermGroupSelector, string groupField, ICollection<SearchGroup<BytesRef>> searchGroups, Sort groupSort, Sort sortWithinGroup, int withinGroupOffset, int maxDocsPerGroup, bool getMaxScores)
    {
        if (isTermGroupSelector)
        {
            return WrapManager(new TopGroupsCollectorManager<BytesRef>(() => new TermGroupSelector(groupField), searchGroups, groupSort, sortWithinGroup, withinGroupOffset, maxDocsPerGroup, getMaxScores));
        }
        else
        {
            ValueSource vs = new BytesRefFieldSource(groupField);
            IList<SearchGroup<MutableValue>> mvalSearchGroups = new List<SearchGroup<MutableValue>>(searchGroups.Count);
            foreach (SearchGroup<BytesRef> mergedTopGroup in searchGroups)
            {
                SearchGroup<MutableValue> sg = new SearchGroup<MutableValue>();
                MutableValueStr groupValue = new MutableValueStr();
                if (mergedTopGroup.GroupValue != null)
                {
                    groupValue.Value.CopyBytes(mergedTopGroup.GroupValue);
                }
                else
                {
                    groupValue.Exists = false;
                }

                sg.GroupValue = groupValue;
                sg.SortValues = mergedTopGroup.SortValues;
                mvalSearchGroups.Add(sg);
            }

            return WrapManager(new TopGroupsCollectorManager<MutableValue>(() => new ValueSourceGroupSelector(vs, new Dictionary<object, object>()), mvalSearchGroups, groupSort, sortWithinGroup, withinGroupOffset, maxDocsPerGroup, getMaxScores));
        }
    }

    private ICollectorManager<ICollector, object> CreateAllGroupsCollectorManager(bool isTermGroupSelector, string groupField)
    {
        if (isTermGroupSelector)
        {
            return WrapManager(new AllGroupsCollectorManager<BytesRef>(() => new TermGroupSelector(groupField)));
        }
        else
        {
            ValueSource vs = new BytesRefFieldSource(groupField);
            return WrapManager(new AllGroupsCollectorManager<MutableValue>(() => new ValueSourceGroupSelector(vs, new Dictionary<object, object>())));
        }
    }

    private void CompareGroupValue<T>(string expected, GroupDocs<T> group)
    {
        if (expected == null)
        {
            if (group.GroupValue == null)
            {
                return;
            }
            else if (group.GroupValue.GetType().IsAssignableFrom(typeof(MutableValueStr)))
            {
                return;
            }
            else if (((BytesRef)(object)group.GroupValue).Length == 0)
            {
                return;
            }

            Fail();
        }

        if (group.GroupValue.GetType().IsAssignableFrom(typeof(BytesRef)))
        {
            AssertEquals(new BytesRef(expected), group.GroupValue);
        }
        else if (group.GroupValue.GetType().IsAssignableFrom(typeof(MutableValueStr)))
        {
            MutableValueStr v = new MutableValueStr();
            v.Value.CopyChars(expected);
            AssertEquals(v, group.GroupValue);
        }
        else
        {
            Fail();
        }
    }

    private ICollection<SearchGroup<BytesRef>> ToByteRefSearchGroups(object groups)
    {
        if (groups == null)
        {
            return null;
        }

        if (groups is ICollection<SearchGroup<BytesRef>> byteGroups)
        {
            return byteGroups;
        }

        ICollection<SearchGroup<MutableValue>> mvalGroups = (ICollection<SearchGroup<MutableValue>>)groups;
        IList<SearchGroup<BytesRef>> result = new List<SearchGroup<BytesRef>>(mvalGroups.Count);
        foreach (SearchGroup<MutableValue> sg in mvalGroups)
        {
            SearchGroup<BytesRef> @out = new SearchGroup<BytesRef>();
            MutableValue mv = sg.GroupValue;
            @out.GroupValue = mv.Exists ? ((MutableValueStr)mv).Value.Get() : null;
            @out.SortValues = sg.SortValues;
            result.Add(@out);
        }

        return result;
    }

    private TopGroups<BytesRef> ToByteTopGroups(object topGroups)
    {
        if (topGroups == null)
        {
            return null;
        }

        if (topGroups is TopGroups<BytesRef> byteTopGroups)
        {
            return byteTopGroups;
        }

        TopGroups<MutableValue> mvalTopGroups = (TopGroups<MutableValue>)topGroups;
        IList<GroupDocs<BytesRef>> groups = new List<GroupDocs<BytesRef>>(mvalTopGroups.Groups.Length);
        foreach (GroupDocs<MutableValue> mvalGd in mvalTopGroups.Groups)
        {
            BytesRef groupValue = mvalGd.GroupValue.Exists ? ((MutableValueStr)mvalGd.GroupValue).Value.Get() : null;
            groups.Add(new GroupDocs<BytesRef>(float.NaN, mvalGd.MaxScore, mvalGd.TotalHits, mvalGd.ScoreDocs, groupValue, mvalGd.GroupSortValues));
        }

        return new TopGroups<BytesRef>(mvalTopGroups.GroupSort, mvalTopGroups.WithinGroupSort, mvalTopGroups.TotalHitCount, mvalTopGroups.TotalGroupedHitCount, groups.ToArray(), float.NaN);
    }

    private class GroupDoc
    {
        internal readonly int id;
        internal readonly BytesRef group;
        internal readonly BytesRef sort1;
        internal readonly BytesRef sort2;
        // content must be "realN ..."
        internal readonly string content;
        internal float score;
        internal float score2;

        public GroupDoc(int id, BytesRef group, BytesRef sort1, BytesRef sort2, string content)
        {
            this.id = id;
            this.group = group;
            this.sort1 = sort1;
            this.sort2 = sort2;
            this.content = content;
        }
    }

    private Sort GetRandomSort()
    {
        IList<SortField> sortFields = new List<SortField>();
        if (Random().NextInt(7) == 2)
        {
            sortFields.Add(SortField.FieldScore);
        }
        else
        {
            if (Random().NextBoolean())
            {
                if (Random().NextBoolean())
                {
                    sortFields.Add(new SortField("sort1", SortFieldType.String, Random().NextBoolean()));
                }
                else
                {
                    sortFields.Add(new SortField("sort2", SortFieldType.String, Random().NextBoolean()));
                }
            }
            else if (Random().NextBoolean())
            {
                sortFields.Add(new SortField("sort1", SortFieldType.String, Random().NextBoolean()));
                sortFields.Add(new SortField("sort2", SortFieldType.String, Random().NextBoolean()));
            }
        }
        // Break ties:
        sortFields.Add(new SortField("id", SortFieldType.Int));
        return new Sort(sortFields.ToArray());
    }

    private IComparer<GroupDoc> GetComparator(Sort sort)
    {
        SortField[] sortFields = sort.GetSort();
        return new AnonymousComparator(sortFields);
    }

    private sealed class AnonymousComparator(SortField[] sortFields) : IComparer<GroupDoc>
    {
        public int Compare(GroupDoc d1, GroupDoc d2)
        {
            foreach (SortField sf in sortFields)
            {
                int cmp;
                if (sf.Type == SortFieldType.Score)
                {
                    if (d1.score > d2.score)
                    {
                        cmp = -1;
                    }
                    else if (d1.score < d2.score)
                    {
                        cmp = 1;
                    }
                    else
                    {
                        cmp = 0;
                    }
                }
                else if (sf.Field.Equals("sort1"))
                {
                    cmp = d1.sort1.CompareTo(d2.sort1);
                }
                else if (sf.Field.Equals("sort2"))
                {
                    cmp = d1.sort2.CompareTo(d2.sort2);
                }
                else
                {
                    AssertEquals(sf.Field, "id");
                    cmp = d1.id - d2.id;
                }

                if (cmp != 0)
                {
                    return sf.Reverse ? -cmp : cmp;
                }
            }
            // Our sort always fully tie breaks:
            Fail();
            return 0;
        }
    }

    private object[] FillFields(GroupDoc d, Sort sort)
    {
        SortField[] sortFields = sort.GetSort();
        object[] fields = new object[sortFields.Length];
        for (int fieldIDX = 0; fieldIDX < sortFields.Length; fieldIDX++)
        {
            object c;
            SortField sf = sortFields[fieldIDX];
            if (sf.Type == SortFieldType.Score)
            {
                c = d.score;
            }
            else if (sf.Field.Equals("sort1"))
            {
                c = d.sort1;
            }
            else if (sf.Field.Equals("sort2"))
            {
                c = d.sort2;
            }
            else
            {
                AssertEquals("id", sf.Field);
                c = d.id;
            }

            fields[fieldIDX] = c;
        }

        return fields;
    }

    private string GroupToString(BytesRef b)
    {
        if (b == null)
        {
            return "null";
        }
        else
        {
            return b.Utf8ToString();
        }
    }

    private TopGroups<BytesRef> SlowGrouping(GroupDoc[] groupDocs, string searchTerm, bool getMaxScores, bool doAllGroups, Sort groupSort, Sort docSort, int topNGroups, int docsPerGroup, int groupOffset, int docOffset)
    {
        IComparer<GroupDoc> groupSortComp = GetComparator(groupSort);

        // Filter by searchTerm first to avoid sorting unnecessary documents
        IList<GroupDoc> filteredDocs = new List<GroupDoc>();
        foreach (GroupDoc d in groupDocs)
        {
            if (d.content.StartsWith(searchTerm, StringComparison.Ordinal))
            {
                filteredDocs.Add(d);
            }
        }

        Collections.Sort(filteredDocs, groupSortComp);
        Dictionary<NullableKey<BytesRef>, IList<GroupDoc>> groups = new Dictionary<NullableKey<BytesRef>, IList<GroupDoc>>();
        IList<BytesRef> sortedGroups = new List<BytesRef>();
        IList<object[]> sortedGroupFields = new List<object[]>();

        int totalHitCount = 0;
        HashSet<BytesRef> knownGroups = new HashSet<BytesRef>();

        // System.out.println("TEST: slowGrouping");
        foreach (GroupDoc d in filteredDocs)
        {
            totalHitCount++;
            // System.out.println("  match id=" + d.id + " score=" + d.score);
            if (doAllGroups)
            {
                if (!knownGroups.Contains(d.group))
                {
                    knownGroups.Add(d.group);
                    // System.out.println("    add group=" + groupToString(d.group));
                }
            }

            if (!groups.TryGetValue(d.group, out IList<GroupDoc> l))
            {
                // System.out.println("    add sortedGroup=" + groupToString(d.group));
                sortedGroups.Add(d.group);
                sortedGroupFields.Add(FillFields(d, groupSort));
                l = new List<GroupDoc>();
                groups[d.group] = l;
            }

            l.Add(d);
        }

        if (groupOffset >= sortedGroups.Count)
        {
            // slice is out of bounds
            TopGroups<BytesRef> empty = new TopGroups<BytesRef>(groupSort.GetSort(), docSort.GetSort(), totalHitCount, 0, new GroupDocs<BytesRef>[0], float.NaN);
            return empty;
        }

        int limit = Math.Min(groupOffset + topNGroups, groups.Count);
        IComparer<GroupDoc> docSortComp = GetComparator(docSort);
        GroupDocs<BytesRef>[] result = new GroupDocs<BytesRef>[limit - groupOffset];
        int totalGroupedHitCount = 0;
        for (int idx = groupOffset; idx < limit; idx++)
        {
            BytesRef group = sortedGroups[idx];
            IList<GroupDoc> docs = groups[group];
            totalGroupedHitCount += docs.Count;
            Collections.Sort(docs, docSortComp);
            ScoreDoc[] hits;
            if (docs.Count > docOffset)
            {
                int docIDXLimit = Math.Min(docOffset + docsPerGroup, docs.Count);
                hits = new ScoreDoc[docIDXLimit - docOffset];
                for (int docIDX = docOffset; docIDX < docIDXLimit; docIDX++)
                {
                    GroupDoc d = docs[docIDX];
                    FieldDoc fd;
                    fd = new FieldDoc(d.id, float.NaN, FillFields(d, docSort));
                    hits[docIDX - docOffset] = fd;
                }
            }
            else
            {
                hits = new ScoreDoc[0];
            }

            result[idx - groupOffset] = new GroupDocs<BytesRef>(float.NaN, 0.0F, new TotalHits(docs.Count, TotalHitsRelation.EqualTo), hits, group, sortedGroupFields[idx]);
        }

        if (doAllGroups)
        {
            return new TopGroups<BytesRef>(new TopGroups<BytesRef>(groupSort.GetSort(), docSort.GetSort(), totalHitCount, totalGroupedHitCount, result, float.NaN), knownGroups.Count);
        }
        else
        {
            return new TopGroups<BytesRef>(groupSort.GetSort(), docSort.GetSort(), totalHitCount, totalGroupedHitCount, result, float.NaN);
        }
    }

    private DirectoryReader GetDocBlockReader(Directory dir, GroupDoc[] groupDocs)
    {
        // Coalesce by group, but in random order:
        Collections.Shuffle(Arrays.AsList(groupDocs), Random());
        Dictionary<NullableKey<BytesRef>, IList<GroupDoc>> groupMap = new Dictionary<NullableKey<BytesRef>, IList<GroupDoc>>();
        IList<BytesRef> groupValues = new List<BytesRef>();

        foreach (GroupDoc groupDoc in groupDocs)
        {
            if (!groupMap.TryGetValue(groupDoc.group, out IList<GroupDoc> list))
            {
                groupValues.Add(groupDoc.group);
                groupMap[groupDoc.group] = list = new List<GroupDoc>();
            }

            list.Add(groupDoc);
        }

        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);
        IList<IList<Document>> updateDocs = new List<IList<Document>>();

        FieldType groupEndType = new FieldType(StringField.TypeNotStored);
        groupEndType.IndexOptions = IndexOptions.Docs;
        groupEndType.OmitNorms = true;

        // System.out.println("TEST: index groups");
        foreach (BytesRef group in groupValues)
        {
            IList<Document> docs = new List<Document>();
            // System.out.println("TEST:   group=" + (group == null ? "null" : group.utf8ToString()));
            foreach (GroupDoc groupValue in groupMap[group])
            {
                Document doc = new Document();
                docs.Add(doc);
                if (groupValue.group != null)
                {
                    doc.Add(NewStringField("group", groupValue.group.Utf8ToString(), Field.Store.Yes));
                    doc.Add(new SortedDocValuesField("group", BytesRef.DeepCopyOf(groupValue.group)));
                }

                doc.Add(NewStringField("sort1", groupValue.sort1.Utf8ToString(), Field.Store.No));
                doc.Add(new SortedDocValuesField("sort1", BytesRef.DeepCopyOf(groupValue.sort1)));
                doc.Add(NewStringField("sort2", groupValue.sort2.Utf8ToString(), Field.Store.No));
                doc.Add(new SortedDocValuesField("sort2", BytesRef.DeepCopyOf(groupValue.sort2)));
                doc.Add(new NumericDocValuesField("id", groupValue.id));
                doc.Add(NewTextField("content", groupValue.content, Field.Store.No));
                // System.out.println("TEST:     doc content=" + groupValue.content + " group=" +
                // (groupValue.group == null ? "null" : groupValue.group.utf8ToString()) + " sort1=" +
                // groupValue.sort1.utf8ToString() + " id=" + groupValue.id);
            }
            // So we can pull filter marking last doc in block:
            Field groupEnd = NewField("groupend", "x", groupEndType);
            docs[docs.Count - 1].Add(groupEnd);
            // Add as a doc block:
            w.AddDocuments(docs);
            if (group != null && Random().NextInt(7) == 4)
            {
                updateDocs.Add(docs);
            }
        }

        foreach (IList<Document> docs in updateDocs)
        {
            // Just replaces docs w/ same docs:
            w.UpdateDocuments(new Term("group", docs[0].Get("group")), docs);
        }

        DirectoryReader r = w.GetReader();
        w.Dispose();

        return r;
    }

    private class ShardState
    {
        public readonly ShardSearcher[] SubSearchers;
        public readonly int[] DocStarts;

        public ShardState(IndexSearcher s)
        {
            IndexReaderContext ctx = s.TopReaderContext;
            IList<LeafReaderContext> leaves = ctx.Leaves;
            SubSearchers = new ShardSearcher[leaves.Count];
            for (int searcherIDX = 0; searcherIDX < SubSearchers.Length; searcherIDX++)
            {
                SubSearchers[searcherIDX] = new ShardSearcher(leaves[searcherIDX], ctx);
            }

            DocStarts = new int[SubSearchers.Length];
            for (int subIDX = 0; subIDX < DocStarts.Length; subIDX++)
            {
                DocStarts[subIDX] = leaves[subIDX].DocBase;
                // System.out.println("docStarts[" + subIDX + "]=" + docStarts[subIDX]);
            }
        }
    }

    public virtual void TestRandom()
    {
        int numberOfRuns = AtLeast(1);
        for (int iter = 0; iter < numberOfRuns; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter);
            }

            int numDocs = AtLeast(100);
            // final int numDocs = _TestUtil.nextInt(random, 5, 20);
            int numGroups = TestUtil.NextInt(Random(), 1, numDocs);

            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: numDocs=" + numDocs + " numGroups=" + numGroups);
            }

            IList<BytesRef> groups = new List<BytesRef>();
            for (int i = 0; i < numGroups; i++)
            {
                string randomValue;
                do
                {
                    // B/c of DV based impl we can't see the difference between an empty string and a null
                    // value.
                    // For that reason we don't generate empty string
                    // groups.
                    randomValue = TestUtil.RandomRealisticUnicodeString(Random());
                    // randomValue = TestUtil.randomSimpleString(random());
                }
                while (randomValue.IsEmpty());

                groups.Add(new BytesRef(randomValue));
            }

            string[] contentStrings = new string[TestUtil.NextInt(Random(), 2, 20)];
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: create fake content");
            }

            for (int contentIDX = 0; contentIDX < contentStrings.Length; contentIDX++)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("real").Append(Random().NextInt(3)).Append(' ');
                int fakeCount = Random().NextInt(10);
                for (int fakeIDX = 0; fakeIDX < fakeCount; fakeIDX++)
                {
                    sb.Append("fake ");
                }

                contentStrings[contentIDX] = sb.ToString();
                if (Verbose)
                {
                    JavaSystem.Out.Println("  content=" + sb.ToString());
                }
            }

            Directory dir = NewDirectory();
            IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
            config.MergePolicy = NewMergePolicy(Random(), false);
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);
            Document doc = new Document();
            Document docNoGroup = new Document();
            Field idvGroupField = new SortedDocValuesField("group", new BytesRef());
            doc.Add(idvGroupField);
            docNoGroup.Add(idvGroupField);

            Field group = NewStringField("group", "", Field.Store.No);
            doc.Add(group);
            docNoGroup.Add(group);
            Field sort1 = new SortedDocValuesField("sort1", new BytesRef());
            doc.Add(sort1);
            docNoGroup.Add(sort1);
            Field sort2 = new SortedDocValuesField("sort2", new BytesRef());
            doc.Add(sort2);
            docNoGroup.Add(sort2);
            Field content = NewTextField("content", "", Field.Store.No);
            doc.Add(content);
            docNoGroup.Add(content);
            NumericDocValuesField idDV = new NumericDocValuesField("id", 0);
            doc.Add(idDV);
            docNoGroup.Add(idDV);
            GroupDoc[] groupDocs = new GroupDoc[numDocs];
            for (int i = 0; i < numDocs; i++)
            {
                BytesRef groupValue;
                if (Random().NextInt(24) == 17)
                {
                    // So we test the "doc doesn't have the group'd
                    // field" case:
                    groupValue = null;
                }
                else
                {
                    groupValue = groups[Random().NextInt(groups.Count)];
                }

                GroupDoc groupDoc = new GroupDoc(i, groupValue, groups[Random().NextInt(groups.Count)], groups[Random().NextInt(groups.Count)], contentStrings[Random().NextInt(contentStrings.Length)]);
                if (Verbose)
                {
                    JavaSystem.Out.Println("  doc content=" + groupDoc.content + " id=" + i + " group=" + (groupDoc.group == null ? "null" : groupDoc.group.Utf8ToString()) + " sort1=" + groupDoc.sort1.Utf8ToString() + " sort2=" + groupDoc.sort2.Utf8ToString());
                }

                groupDocs[i] = groupDoc;
                if (groupDoc.group != null)
                {
                    group.SetStringValue(groupDoc.group.Utf8ToString());
                    idvGroupField.SetBytesValue(BytesRef.DeepCopyOf(groupDoc.group));
                }
                else
                {
                    // TODO: not true
                    // Must explicitly set empty string, else eg if
                    // the segment has all docs missing the field then
                    // we get null back instead of empty BytesRef:
                    idvGroupField.SetBytesValue(new BytesRef());
                }

                sort1.SetBytesValue(BytesRef.DeepCopyOf(groupDoc.sort1));
                sort2.SetBytesValue(BytesRef.DeepCopyOf(groupDoc.sort2));
                content.SetStringValue(groupDoc.content);
                idDV.SetLongValue(groupDoc.id);
                if (groupDoc.group == null)
                {
                    w.AddDocument(docNoGroup);
                }
                else
                {
                    w.AddDocument(doc);
                }
            }

            GroupDoc[] groupDocsByID = ArrayUtil.CopyOfSubArray(groupDocs, 0, groupDocs.Length);
            DirectoryReader r = w.GetReader();
            w.Dispose();

            NumericDocValues values = MultiDocValues.GetNumericValues(r, "id");
            int[] docIDToID = new int[r.MaxDoc];
            for (int i = 0; i < r.MaxDoc; i++)
            {
                AssertEquals(i, values.NextDoc());
                docIDToID[i] = (int)values.LongValue;
            }

            DirectoryReader rBlocks = null;
            Directory dirBlocks = null;
            IndexSearcher s = NewSearcher(r);
            // This test relies on the fact that longer fields produce lower scores
            s.Similarity = new BM25Similarity();

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: searcher=" + s);
            }

            ShardState shards = new ShardState(s);

            HashSet<int> seenIDs = new HashSet<int>();
            for (int contentID = 0; contentID < 3; contentID++)
            {
                ScoreDoc[] hits = s.Search(new TermQuery(new Term("content", "real" + contentID)), numDocs).ScoreDocs;
                foreach (ScoreDoc hit in hits)
                {
                    int idValue = docIDToID[hit.Doc];
                    GroupDoc gd = groupDocs[idValue];
                    seenIDs.Add(idValue);
                    AssertTrue(gd.score == 0.0);
                    gd.score = hit.Score;
                    AssertEquals(gd.id, idValue);
                }
            }

            // make sure all groups were seen across the hits
            AssertEquals(groupDocs.Length, seenIDs.Count);

            foreach (GroupDoc gd in groupDocs)
            {
                AssertTrue(float.IsFinite(gd.score));
                AssertTrue(gd.score >= 0.0);
            }

            // Build 2nd index, where docs are added in blocks by
            // group, so we can use single pass collector
            dirBlocks = NewDirectory();
            rBlocks = GetDocBlockReader(dirBlocks, groupDocs);
            Query lastDocInBlock = new TermQuery(new Term("groupend", "x"));

            // final IndexSearcher sBlocks = newSearcher(rBlocks);
            // BlockGroupingCollectorManager does not support INTRA_SEGMENT concurrency (requires more
            // work).
            IndexSearcher sBlocks = NewSearcher(rBlocks, Random().NextBoolean(), Random().NextBoolean(), Concurrency.InterSegment);
            // This test relies on the fact that longer fields produce lower scores
            sBlocks.Similarity = new BM25Similarity();
            ShardState shardsBlocks = new ShardState(sBlocks);

            // ReaderBlocks only increases maxDoc() vs reader, which
            // means a monotonic shift in scores, so we can
            // reliably remap them w/ Map:
            Dictionary<string, Dictionary<float, float>> scoreMap = new Dictionary<string, Dictionary<float, float>>();

            values = MultiDocValues.GetNumericValues(rBlocks, "id");
            AssertNotNull(values);
            int[] docIDToIDBlocks = new int[rBlocks.MaxDoc];
            for (int i = 0; i < rBlocks.MaxDoc; i++)
            {
                AssertEquals(i, values.NextDoc());
                docIDToIDBlocks[i] = (int)values.LongValue;
            }

            // Tricky: must separately set .score2, because the doc
            // block index was created with possible deletions!
            // System.out.println("fixup score2");
            for (int contentID = 0; contentID < 3; contentID++)
            {
                // System.out.println("  term=real" + contentID);
                Dictionary<float, float> termScoreMap = new Dictionary<float, float>();
                scoreMap.Put("real" + contentID, termScoreMap);
                // System.out.println("term=real" + contentID + " dfold=" + s.docFreq(new Term("content",
                // "real"+contentID)) +
                // " dfnew=" + sBlocks.docFreq(new Term("content", "real"+contentID)));
                ScoreDoc[] hits = sBlocks.Search(new TermQuery(new Term("content", "real" + contentID)), numDocs).ScoreDocs;
                foreach (ScoreDoc hit in hits)
                {
                    GroupDoc gd = groupDocsByID[docIDToIDBlocks[hit.Doc]];
                    AssertTrue(gd.score2 == 0.0);
                    gd.score2 = hit.Score;
                    AssertEquals(gd.id, docIDToIDBlocks[hit.Doc]);
                    // System.out.println("    score=" + gd.score + " score2=" + hit.score + " id=" +
                    // docIDToIDBlocks[hit.doc]);
                    termScoreMap.Put(gd.score, gd.score2);
                }
            }

            for (int searchIter = 0; searchIter < 100; searchIter++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("\nTEST: searchIter=" + searchIter);
                }

                string searchTerm = "real" + Random().NextInt(3);
                bool getMaxScores = Random().NextBoolean();
                Sort groupSort = GetRandomSort();
                // final Sort groupSort = new Sort(new SortField[] {new SortField("sort1",
                // SortField.STRING), new SortField("id", SortField.INT)});
                Sort docSort = GetRandomSort();
                int topNGroups = TestUtil.NextInt(Random(), 1, 30);
                // final int topNGroups = 10;
                int docsPerGroup = TestUtil.NextInt(Random(), 1, 50);
                int groupOffset = TestUtil.NextInt(Random(), 0, (topNGroups - 1) / 2);
                // final int groupOffset = 0;
                int docOffset = TestUtil.NextInt(Random(), 0, docsPerGroup - 1);
                // final int docOffset = 0;
                bool doCache = Random().NextBoolean();
                bool doAllGroups = Random().NextBoolean();
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: groupSort=" + groupSort + " docSort=" + docSort + " searchTerm=" + searchTerm + " dF=" + r.GetDocFreq(new Term("content", searchTerm)) + " dFBlock=" + rBlocks.GetDocFreq(new Term("content", searchTerm)) + " topNGroups=" + topNGroups + " groupOffset=" + groupOffset + " docOffset=" + docOffset + " doCache=" + JavaText.Format(doCache) + " docsPerGroup=" + docsPerGroup + " doAllGroups=" + JavaText.Format(doAllGroups) + " getMaxScores=" + JavaText.Format(getMaxScores));
                }

                string groupField = "group";
                if (Verbose)
                {
                    JavaSystem.Out.Println("  groupField=" + groupField);
                }

                bool isTermGroupSelector = Random().NextBoolean();
                ICollectorManager<ICollector, object> firstPassManager = CreateFirstPassCollectorManager(isTermGroupSelector, groupField, groupSort, groupOffset, topNGroups);

                IList<ICollectorManager<ICollector, object>> firstRoundManagers = new List<ICollectorManager<ICollector, object>>();
                firstRoundManagers.Add(firstPassManager);
                if (doAllGroups)
                {
                    firstRoundManagers.Add(CreateAllGroupsCollectorManager(isTermGroupSelector, groupField));
                }

                ICollectorManager<ICollector, object[]> firstRoundManager = new MultiCollectorManager(firstRoundManagers.ToArray());

                // Search top reader:
                Query query = new TermQuery(new Term("content", searchTerm));
                CachingCollectorManager<ICollector, object[]> cachingManager;
                object[] firstRoundResults;
                if (doCache)
                {
                    double maxCacheMB = Random().NextDouble();
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: maxCacheMB=" + JavaText.Format(maxCacheMB));
                    }

                    cachingManager = new CachingCollectorManager<ICollector, object[]>(firstRoundManager, true, maxCacheMB, null);
                    firstRoundResults = s.Search(query, cachingManager);
                }
                else
                {
                    cachingManager = null;
                    firstRoundResults = s.Search(query, firstRoundManager);
                }

                // Get 1st pass top groups
                ICollection<SearchGroup<BytesRef>> topGroups = ToByteRefSearchGroups(firstRoundResults[0]);
                TopGroups<BytesRef> groupsResult;
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: first pass topGroups");
                    foreach (SearchGroup<BytesRef> searchGroup in topGroups)
                    {
                        JavaSystem.Out.Println("  " + (searchGroup.GroupValue == null ? "null" : searchGroup.GroupValue) + ": " + Arrays.ToString(searchGroup.SortValues));
                    }
                }

                // Get 1st pass top groups using shards
                TopGroups<BytesRef> topGroupsShards = SearchShards(shards.SubSearchers, query, groupSort, docSort, groupOffset, topNGroups, docOffset, docsPerGroup, getMaxScores, true, true);
                ICollectorManager<ICollector, object> secondPassManager;
                if (topGroups != null && !topGroups.IsEmpty())
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: topGroups");
                        foreach (SearchGroup<BytesRef> searchGroup in topGroups)
                        {
                            JavaSystem.Out.Println("  " + (searchGroup.GroupValue == null ? "null" : searchGroup.GroupValue.Utf8ToString()) + ": " + Arrays.ToString(searchGroup.SortValues));
                        }
                    }

                    secondPassManager = CreateSecondPassCollectorManager(isTermGroupSelector, groupField, topGroups, groupSort, docSort, docOffset, docsPerGroup, getMaxScores);

                    TopGroups<BytesRef> secondPassResult;
                    if (cachingManager != null && cachingManager.IsCached)
                    {
                        if (Verbose)
                        {
                            JavaSystem.Out.Println("TEST: cache is intact");
                        }

                        secondPassResult = ToByteTopGroups(cachingManager.Replay(secondPassManager));
                    }
                    else
                    {
                        if (cachingManager != null && Verbose)
                        {
                            JavaSystem.Out.Println("TEST: cache was too large");
                        }

                        secondPassResult = ToByteTopGroups(s.Search(query, secondPassManager));
                    }

                    if (doAllGroups)
                    {
                        int allGroupsCount = firstRoundResults[1] is ICollection<BytesRef> brGroups ? brGroups.Count : ((ICollection<MutableValue>)firstRoundResults[1]).Count;
                        groupsResult = new TopGroups<BytesRef>(secondPassResult, allGroupsCount);
                    }
                    else
                    {
                        groupsResult = secondPassResult;
                    }
                }
                else
                {
                    TopGroups<BytesRef> empty = new TopGroups<BytesRef>(groupSort.GetSort(), docSort.GetSort(), 0, 0, new GroupDocs<BytesRef>[0], float.NaN);
                    groupsResult = empty;
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST:   no results");
                    }
                }

                TopGroups<BytesRef> expectedGroups = SlowGrouping(groupDocs, searchTerm, getMaxScores, doAllGroups, groupSort, docSort, topNGroups, docsPerGroup, groupOffset, docOffset);

                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: expected groups totalGroupedHitCount=" + expectedGroups.TotalGroupedHitCount);
                    foreach (GroupDocs<BytesRef> gd in expectedGroups.Groups)
                    {
                        JavaSystem.Out.Println("  group=" + (gd.GroupValue == null ? "null" : gd.GroupValue) + " totalHits=" + gd.TotalHits.Value + " scoreDocs.len=" + gd.ScoreDocs.Length);
                        foreach (ScoreDoc sd in gd.ScoreDocs)
                        {
                            JavaSystem.Out.Println("    id=" + sd.Doc + " score=" + sd.Score);
                        }
                    }

                    JavaSystem.Out.Println("TEST: matched groups totalGroupedHitCount=" + groupsResult.TotalGroupedHitCount);
                    foreach (GroupDocs<BytesRef> gd in groupsResult.Groups)
                    {
                        JavaSystem.Out.Println("  group=" + (gd.GroupValue == null ? "null" : gd.GroupValue) + " totalHits=" + gd.TotalHits.Value);
                        foreach (ScoreDoc sd in gd.ScoreDocs)
                        {
                            JavaSystem.Out.Println("    id=" + docIDToID[sd.Doc] + " score=" + sd.Score);
                        }
                    }

                    if (searchIter == 14)
                    {
                        for (int docIDX = 0; docIDX < s.IndexReader.MaxDoc; docIDX++)
                        {
                            JavaSystem.Out.Println("ID=" + docIDToID[docIDX] + " explain=" + s.Explain(query, docIDX));
                        }
                    }

                    JavaSystem.Out.Println("TEST: matched-merged groups totalGroupedHitCount=" + topGroupsShards.TotalGroupedHitCount);
                    foreach (GroupDocs<BytesRef> gd in topGroupsShards.Groups)
                    {
                        JavaSystem.Out.Println("  group=" + (gd.GroupValue == null ? "null" : gd.GroupValue) + " totalHits=" + gd.TotalHits.Value);
                        foreach (ScoreDoc sd in gd.ScoreDocs)
                        {
                            JavaSystem.Out.Println("    id=" + docIDToID[sd.Doc] + " score=" + sd.Score);
                        }
                    }
                }

                AssertEquals(docIDToID, expectedGroups, groupsResult, true, true, true);

                // Confirm merged shards match:
                AssertEquals(docIDToID, expectedGroups, topGroupsShards, true, false, true);
                VerifyShards(shards.DocStarts, topGroupsShards);
                Weight lastDocInBlockWeight = sBlocks.CreateWeight(sBlocks.Rewrite(lastDocInBlock), ScoreMode.CompleteNoScores, 1);
                BlockGroupingCollectorManager<BytesRef> blockManager = new BlockGroupingCollectorManager<BytesRef>(groupSort, groupOffset, topNGroups, groupSort.NeedsScores || docSort.NeedsScores, lastDocInBlockWeight, docSort, docOffset, docOffset + docsPerGroup);

                // Get block grouping result:
                TopGroups<BytesRef> tempTopGroupsBlocks;
                int allGroupsCount2;
                if (doAllGroups)
                {
                    AllGroupsCollectorManager<BytesRef> allGroupsManager2 = new AllGroupsCollectorManager<BytesRef>(() => new TermGroupSelector(groupField));
                    ICollectorManager<ICollector, object[]> blockRoundManager = new MultiCollectorManager(WrapManager(blockManager), WrapManager(allGroupsManager2));
                    object[] blockResults = sBlocks.Search(query, blockRoundManager);
                    tempTopGroupsBlocks = ToByteTopGroups(blockResults[0]);
                    allGroupsCount2 = ((ICollection<BytesRef>)blockResults[1]).Count;
                }
                else
                {
                    tempTopGroupsBlocks = sBlocks.Search(query, blockManager);
                    allGroupsCount2 = 0;
                }

                TopGroups<BytesRef> groupsResultBlocks;
                if (doAllGroups && tempTopGroupsBlocks.TotalGroupCount != null)
                {
                    AssertEquals((int)tempTopGroupsBlocks.TotalGroupCount, allGroupsCount2);
                    groupsResultBlocks = new TopGroups<BytesRef>(tempTopGroupsBlocks, allGroupsCount2);
                }
                else
                {
                    groupsResultBlocks = tempTopGroupsBlocks;
                }

                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: block groups totalGroupedHitCount=" + groupsResultBlocks.TotalGroupedHitCount);
                    bool first = true;
                    foreach (GroupDocs<BytesRef> gd in groupsResultBlocks.Groups)
                    {
                        JavaSystem.Out.Println("  group=" + (gd.GroupValue == null ? "null" : gd.GroupValue.Utf8ToString()) + " totalHits=" + gd.TotalHits.Value);
                        foreach (ScoreDoc sd in gd.ScoreDocs)
                        {
                            JavaSystem.Out.Println("    id=" + docIDToIDBlocks[sd.Doc] + " score=" + sd.Score);
                            if (first)
                            {
                                JavaSystem.Out.Println("explain: " + sBlocks.Explain(query, sd.Doc));
                                first = false;
                            }
                        }
                    }
                }

                // Get shard'd block grouping result:
                TopGroups<BytesRef> topGroupsBlockShards = SearchShards(shardsBlocks.SubSearchers, query, groupSort, docSort, groupOffset, topNGroups, docOffset, docsPerGroup, getMaxScores, false, false);

                // Fixup scores for reader2
                foreach (GroupDocs<BytesRef> groupDocsHits in expectedGroups.Groups)
                {
                    foreach (ScoreDoc hit in groupDocsHits.ScoreDocs)
                    {
                        GroupDoc gd = groupDocsByID[hit.Doc];
                        AssertEquals(gd.id, hit.Doc);
                        // System.out.println("fixup score " + hit.score + " to " + gd.score2 + " vs " +
                        // gd.score);
                        hit.Score = gd.score2;
                    }
                }

                SortField[] sortFields = groupSort.GetSort();
                Dictionary<float, float> termScoreMap = scoreMap.GetValueOrDefault(searchTerm);
                for (int groupSortIDX = 0; groupSortIDX < sortFields.Length; groupSortIDX++)
                {
                    if (sortFields[groupSortIDX].Type == SortFieldType.Score)
                    {
                        foreach (GroupDocs<BytesRef> groupDocsHits in expectedGroups.Groups)
                        {
                            if (groupDocsHits.GroupSortValues != null)
                            {
                                // System.out.println("remap " + groupDocsHits.groupSortValues[groupSortIDX] + "
                                // to " + termScoreMap.get(groupDocsHits.groupSortValues[groupSortIDX]));
                                groupDocsHits.GroupSortValues[groupSortIDX] = termScoreMap[(float)groupDocsHits.GroupSortValues[groupSortIDX]];
                                AssertNotNull(groupDocsHits.GroupSortValues[groupSortIDX]);
                            }
                        }
                    }
                }

                SortField[] docSortFields = docSort.GetSort();
                for (int docSortIDX = 0; docSortIDX < docSortFields.Length; docSortIDX++)
                {
                    if (docSortFields[docSortIDX].Type == SortFieldType.Score)
                    {
                        foreach (GroupDocs<BytesRef> groupDocsHits in expectedGroups.Groups)
                        {
                            foreach (ScoreDoc _hit in groupDocsHits.ScoreDocs)
                            {
                                FieldDoc hit = (FieldDoc)_hit;
                                if (hit.Fields != null)
                                {
                                    hit.Fields.SetValue(termScoreMap[(float)hit.Fields.GetValue(docSortIDX)], docSortIDX);
                                    AssertNotNull(hit.Fields.GetValue(docSortIDX));
                                }
                            }
                        }
                    }
                }

                AssertEquals(docIDToIDBlocks, expectedGroups, groupsResultBlocks, false, true, false);
                AssertEquals(docIDToIDBlocks, expectedGroups, topGroupsBlockShards, false, false, false);
            }

            r.Dispose();
            dir.Dispose();

            rBlocks.Dispose();
            dirBlocks.Dispose();
        }
    }

    private void VerifyShards(int[] docStarts, TopGroups<BytesRef> topGroups)
    {
        foreach (GroupDocs<BytesRef> group in topGroups.Groups)
        {
            for (int hitIDX = 0; hitIDX < group.ScoreDocs.Length; hitIDX++)
            {
                ScoreDoc sd = group.ScoreDocs[hitIDX];
                AssertEquals("doc=" + sd.Doc + " wrong shard", ReaderUtil.GetSubIndex(sd.Doc, docStarts), sd.ShardIndex);
            }
        }
    }

    private TopGroups<BytesRef> SearchShards(ShardSearcher[] subSearchers, Query query, Sort groupSort, Sort docSort, int groupOffset, int topNGroups, int docOffset, int topNDocs, bool getMaxScores, bool canUseIDV, bool preFlex)
    {
        // TODO: swap in caching, all groups collector hereassertEquals(expected.totalHitCount,
        // actual.totalHitCount);
        // too...
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: " + subSearchers.Length + " shards: " + Arrays.ToString(subSearchers) + " canUseIDV=" + JavaText.Format(canUseIDV));
        }
        // Run 1st pass collector to get top groups per shard
        IList<ICollection<SearchGroup<BytesRef>>> shardGroups = new List<ICollection<SearchGroup<BytesRef>>>();
        string groupField = "group";

        // TermGroupSelector or ValueSourceGroupSelector
        bool isTermGroupSelector = Random().NextBoolean();

        for (int shardIDX = 0; shardIDX < subSearchers.Length; shardIDX++)
        {
            ICollectorManager<ICollector, object> firstPassGroupingCollectorManager = CreateFirstPassCollectorManager(isTermGroupSelector, groupField, groupSort, 0, groupOffset + topNGroups);

            if (Verbose)
            {
                JavaSystem.Out.Println("  shard=" + shardIDX + " groupField=" + groupField);
                JavaSystem.Out.Println("    1st pass collector manager=" + firstPassGroupingCollectorManager);
            }

            ICollection<SearchGroup<BytesRef>> topGroups = ToByteRefSearchGroups(subSearchers[shardIDX].Search(query, firstPassGroupingCollectorManager));
            if (Verbose)
            {
                JavaSystem.Out.Println("  shard " + shardIDX + " s=" + subSearchers[shardIDX] + " totalGroupedHitCount=?" + " " + topGroups.Count + " groups:");
                foreach (SearchGroup<BytesRef> group in topGroups)
                {
                    JavaSystem.Out.Println("    " + GroupToString(group.GroupValue) + " groupSort=" + Arrays.ToString(group.SortValues));
                }
            }

            shardGroups.Add(topGroups);
        }

        ICollection<SearchGroup<BytesRef>> mergedTopGroups = SearchGroup<BytesRef>.Merge(shardGroups, groupOffset, topNGroups, groupSort);
        if (Verbose)
        {
            JavaSystem.Out.Println(" top groups merged:");
            JavaSystem.Out.Println("    " + mergedTopGroups.Count + " top groups:");
            foreach (SearchGroup<BytesRef> group in mergedTopGroups)
            {
                JavaSystem.Out.Println("    [" + GroupToString(group.GroupValue) + "] groupSort=" + Arrays.ToString(group.SortValues));
            }
        }

        if (!mergedTopGroups.IsEmpty())
        {
            // Now 2nd pass:
            IList<TopGroups<BytesRef>> shardTopGroups = new List<TopGroups<BytesRef>>(subSearchers.Length);
            for (int shardIDX = 0; shardIDX < subSearchers.Length; shardIDX++)
            {
                ICollectorManager<ICollector, object> secondPassCollectorManager = CreateSecondPassCollectorManager(isTermGroupSelector, groupField, mergedTopGroups, groupSort, docSort, 0, docOffset + topNDocs, getMaxScores);
                object topGroupsRaw = subSearchers[shardIDX].Search(query, secondPassCollectorManager);
                shardTopGroups.Add(ToByteTopGroups(topGroupsRaw));
                if (Verbose)
                {
                    JavaSystem.Out.Println(" " + shardTopGroups[shardIDX].Groups.Length + " shard[" + shardIDX + "] groups:");
                    foreach (GroupDocs<BytesRef> group in shardTopGroups[shardIDX].Groups)
                    {
                        JavaSystem.Out.Println("    [" + GroupToString(group.GroupValue) + "] groupSort=" + Arrays.ToString(group.GroupSortValues) + " numDocs=" + group.ScoreDocs.Length);
                    }
                }
            }

            TopGroups<BytesRef> mergedGroups = TopGroups<BytesRef>.Merge(shardTopGroups, groupSort, docSort, docOffset, topNDocs, TopGroups<BytesRef>.ScoreMergeMode.None);
            if (Verbose)
            {
                JavaSystem.Out.Println(" " + mergedGroups.Groups.Length + " merged groups:");
                foreach (GroupDocs<BytesRef> group in mergedGroups.Groups)
                {
                    JavaSystem.Out.Println("    [" + GroupToString(group.GroupValue) + "] groupSort=" + Arrays.ToString(group.GroupSortValues) + " numDocs=" + group.ScoreDocs.Length);
                }
            }

            return mergedGroups;
        }
        else
        {
            TopGroups<BytesRef> empty = new TopGroups<BytesRef>(groupSort.GetSort(), docSort.GetSort(), 0, 0, new GroupDocs<BytesRef>[0], float.NaN);
            return empty;
        }
    }

    private void AssertEquals(int[] docIDtoID, TopGroups<BytesRef> expected, TopGroups<BytesRef> actual, bool verifyGroupValues, bool verifyTotalGroupCount, bool idvBasedImplsUsed)
    {
        if (expected.Groups.Length == 0)
        {
            AssertEquals(0, actual.Groups.Length);
            return;
        }

        AssertNotNull(actual);

        AssertEquals("expected.groups.length != actual.groups.length", expected.Groups.Length, actual.Groups.Length);
        AssertEquals("expected.totalHitCount != actual.totalHitCount", expected.TotalHitCount, actual.TotalHitCount);
        AssertEquals("expected.totalGroupedHitCount != actual.totalGroupedHitCount", expected.TotalGroupedHitCount, actual.TotalGroupedHitCount);
        if (expected.TotalGroupCount != null && verifyTotalGroupCount)
        {
            AssertEquals("expected.totalGroupCount != actual.totalGroupCount", expected.TotalGroupCount, actual.TotalGroupCount);
        }

        for (int groupIDX = 0; groupIDX < expected.Groups.Length; groupIDX++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("  check groupIDX=" + groupIDX);
            }

            GroupDocs<BytesRef> expectedGroup = expected.Groups[groupIDX];
            GroupDocs<BytesRef> actualGroup = actual.Groups[groupIDX];
            if (verifyGroupValues)
            {
                if (idvBasedImplsUsed)
                {
                    if (actualGroup.GroupValue.Length == 0)
                    {
                        AssertNull(expectedGroup.GroupValue);
                    }
                    else
                    {
                        AssertEquals(expectedGroup.GroupValue, actualGroup.GroupValue);
                    }
                }
                else
                {
                    AssertEquals(expectedGroup.GroupValue, actualGroup.GroupValue);
                }
            }

            AssertArrayEquals(expectedGroup.GroupSortValues, actualGroup.GroupSortValues);

            // TODO
            // assertEquals(expectedGroup.maxScore, actualGroup.maxScore);
            AssertEquals(expectedGroup.TotalHits.Value, actualGroup.TotalHits.Value);
            ScoreDoc[] expectedFDs = expectedGroup.ScoreDocs;
            ScoreDoc[] actualFDs = actualGroup.ScoreDocs;

            AssertEquals(expectedFDs.Length, actualFDs.Length);
            for (int docIDX = 0; docIDX < expectedFDs.Length; docIDX++)
            {
                FieldDoc expectedFD = (FieldDoc)expectedFDs[docIDX];
                FieldDoc actualFD = (FieldDoc)actualFDs[docIDX];
                // System.out.println("  actual doc=" + docIDtoID[actualFD.doc] + " score=" +
                // actualFD.score);
                AssertEquals(expectedFD.Doc, docIDtoID[actualFD.Doc]);
                AssertArrayEquals(expectedFD.Fields, actualFD.Fields);
            }
        }
    }

    private class ShardSearcher : IndexSearcher
    {
        private readonly LeafReaderContext ctx;

        public ShardSearcher(LeafReaderContext ctx, IndexReaderContext parent) : base(parent)
        {
            this.ctx = ctx;
        }

        public override T Search<C, T>(Query query, ICollectorManager<C, T> collectorManager)
        {
            C collector = collectorManager.NewCollector();
            Weight weight = CreateWeight(Rewrite(query), collector.ScoreMode, 1);
            SearchLeaf(ctx, 0, DocIdSetIterator.NoMoreDocs, weight, collector);
            return collectorManager.Reduce(Collections.SingletonList(collector));
        }

        public override TopDocs Search(Query query, int n)
        {
            throw new NotSupportedException("Use search(Weight, CollectorManager) instead");
        }

        public override TopFieldDocs Search(Query query, int n, Sort sort)
        {
            throw new NotSupportedException("Use search(Weight, CollectorManager) instead");
        }

        public override TopFieldDocs Search(Query query, int n, Sort sort, bool doDocScores)
        {
            throw new NotSupportedException("Use search(Weight, CollectorManager) instead");
        }

        public override TopDocs SearchAfter(ScoreDoc after, Query query, int n)
        {
            throw new NotSupportedException("Not implemented yet");
        }

        public override TopDocs SearchAfter(ScoreDoc after, Query query, int n, Sort sort)
        {
            throw new NotSupportedException("Not implemented yet");
        }

        public override TopFieldDocs SearchAfter(ScoreDoc after, Query query, int n, Sort sort, bool doDocScores)
        {
            throw new NotSupportedException("Not implemented yet");
        }

        public override string ToString()
        {
            return "ShardSearcher(" + ctx.Reader + ")";
        }
    }
}
