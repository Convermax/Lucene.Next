using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.ValueSources;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Grouping;

public class TestAllGroupHeadsCollector : LuceneTestCase
{
    public virtual void TestBasic()
    {
        string groupField = "author";
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);
        DocValuesType valueType = DocValuesType.Sorted;

        // 0
        Document doc = new Document();
        AddGroupField(doc, groupField, "author1", valueType);
        doc.Add(NewTextField("content", "random text", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 1));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("1")));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        AddGroupField(doc, groupField, "author1", valueType);
        doc.Add(NewTextField("content", "some more random text blob", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 2));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("2")));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        AddGroupField(doc, groupField, "author1", valueType);
        doc.Add(NewTextField("content", "some more random textual data", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 3));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("3")));
        w.AddDocument(doc);
        w.Commit(); // To ensure a second segment

        // 3
        doc = new Document();
        AddGroupField(doc, groupField, "author2", valueType);
        doc.Add(NewTextField("content", "some random text", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 4));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("4")));
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddGroupField(doc, groupField, "author3", valueType);
        doc.Add(NewTextField("content", "some more random text", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 5));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("5")));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        AddGroupField(doc, groupField, "author3", valueType);
        doc.Add(NewTextField("content", "random blob", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 6));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("6")));
        w.AddDocument(doc);

        // 6 -- no author field
        doc = new Document();
        doc.Add(NewTextField("content", "random word stuck in alot of other text", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 6));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("6")));
        w.AddDocument(doc);

        // 7 -- no author field
        doc = new Document();
        doc.Add(NewTextField("content", "random word stuck in alot of other text", Field.Store.No));
        doc.Add(new NumericDocValuesField("id_1", 7));
        doc.Add(new SortedDocValuesField("id_2", new BytesRef("7")));
        w.AddDocument(doc);

        IndexReader reader = w.GetReader();
        IndexSearcher indexSearcher = NewSearcher(reader);

        w.Dispose();
        int maxDoc = reader.MaxDoc;

        Sort sortWithinGroup = new Sort(new SortField("id_1", SortFieldType.Int, true));
        int[] groupHeads = SearchRandomGroupHeads(indexSearcher, groupField, sortWithinGroup, new TermQuery(new Term("content", "random")), maxDoc, out IBits groupHeadsBits);
        AssertTrue(ArrayContains(new int[] { 2, 3, 5, 7 }, groupHeads));
        AssertTrue(OpenBitSetContains(new int[] { 2, 3, 5, 7 }, groupHeadsBits, maxDoc));

        groupHeads = SearchRandomGroupHeads(indexSearcher, groupField, sortWithinGroup, new TermQuery(new Term("content", "some")), maxDoc, out groupHeadsBits);
        AssertTrue(ArrayContains(new int[] { 2, 3, 4 }, groupHeads));
        AssertTrue(OpenBitSetContains(new int[] { 2, 3, 4 }, groupHeadsBits, maxDoc));

        groupHeads = SearchRandomGroupHeads(indexSearcher, groupField, sortWithinGroup, new TermQuery(new Term("content", "blob")), maxDoc, out groupHeadsBits);
        AssertTrue(ArrayContains(new int[] { 1, 5 }, groupHeads));
        AssertTrue(OpenBitSetContains(new int[] { 1, 5 }, groupHeadsBits, maxDoc));

        // STRING sort type triggers different implementation
        Sort sortWithinGroup2 = new Sort(new SortField("id_2", SortFieldType.String, true));
        groupHeads = SearchRandomGroupHeads(indexSearcher, groupField, sortWithinGroup2, new TermQuery(new Term("content", "random")), maxDoc, out groupHeadsBits);
        AssertTrue(ArrayContains(new int[] { 2, 3, 5, 7 }, groupHeads));
        AssertTrue(OpenBitSetContains(new int[] { 2, 3, 5, 7 }, groupHeadsBits, maxDoc));

        Sort sortWithinGroup3 = new Sort(new SortField("id_2", SortFieldType.String, false));
        groupHeads = SearchRandomGroupHeads(indexSearcher, groupField, sortWithinGroup3, new TermQuery(new Term("content", "random")), maxDoc, out groupHeadsBits);
        // 7 b/c higher doc id wins, even if order of field is in not in reverse.
        AssertTrue(ArrayContains(new int[] { 0, 3, 4, 6 }, groupHeads));
        AssertTrue(OpenBitSetContains(new int[] { 0, 3, 4, 6 }, groupHeadsBits, maxDoc));

        // query that matches no documents should return empty group heads
        groupHeads = SearchRandomGroupHeads(indexSearcher, groupField, sortWithinGroup, new TermQuery(new Term("content", "nonexistent")), maxDoc, out groupHeadsBits);
        AssertEquals(0, groupHeads.Length);
        AssertEquals(0, ((FixedBitSet)groupHeadsBits).Cardinality());

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        int numberOfRuns = AtLeast(1);
        for (int iter = 0; iter < numberOfRuns; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Printf(Locale.Root, "TEST: iter=%d total=%d%n", iter, numberOfRuns);
            }

            int numDocs = TestUtil.NextInt(Random(), 100, 1000) * RandomMultiplier;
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
                    // For that reason we don't generate empty string groups.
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
                    JavaSystem.Out.Println("  content=" + sb);
                }
            }

            Directory dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));

            Document doc = new Document();
            Document docNoGroup = new Document();
            Field valuesField = new SortedDocValuesField("group", new BytesRef());
            doc.Add(valuesField);
            Field sort1 = new SortedDocValuesField("sort1", new BytesRef());
            doc.Add(sort1);
            docNoGroup.Add(sort1);
            Field sort2 = new SortedDocValuesField("sort2", new BytesRef());
            doc.Add(sort2);
            docNoGroup.Add(sort2);
            Field sort3 = new SortedDocValuesField("sort3", new BytesRef());
            doc.Add(sort3);
            docNoGroup.Add(sort3);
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

                GroupDoc groupDoc = new GroupDoc(i, groupValue, groups[Random().NextInt(groups.Count)], groups[Random().NextInt(groups.Count)], new BytesRef(string.Format(Locale.Root, "{0:D5}", i)), contentStrings[Random().NextInt(contentStrings.Length)]);

                if (Verbose)
                {
                    JavaSystem.Out.Println("  doc content=" + groupDoc.content + " id=" + i + " group=" + (groupDoc.group == null ? "null" : groupDoc.group.Utf8ToString()) + " sort1=" + groupDoc.sort1.Utf8ToString() + " sort2=" + groupDoc.sort2.Utf8ToString() + " sort3=" + groupDoc.sort3.Utf8ToString());
                }

                groupDocs[i] = groupDoc;
                if (groupDoc.group != null)
                {
                    valuesField.SetBytesValue(new BytesRef(groupDoc.group.Utf8ToString()));
                }

                sort1.SetBytesValue(groupDoc.sort1);
                sort2.SetBytesValue(groupDoc.sort2);
                sort3.SetBytesValue(groupDoc.sort3);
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

            DirectoryReader r = w.GetReader();
            w.Dispose();

            NumericDocValues values = MultiDocValues.GetNumericValues(r, "id");
            int[] docIDToFieldId = new int[numDocs];
            int[] fieldIdToDocID = new int[numDocs];
            for (int i = 0; i < numDocs; i++)
            {
                AssertEquals(i, values.NextDoc());
                int fieldId = (int)values.LongValue;
                docIDToFieldId[i] = fieldId;
                fieldIdToDocID[fieldId] = i;
            }

            IndexSearcher s = NewSearcher(r);

            HashSet<int> seenIDs = new HashSet<int>();
            for (int contentID = 0; contentID < 3; contentID++)
            {
                ScoreDoc[] hits = s.Search(new TermQuery(new Term("content", "real" + contentID)), numDocs).ScoreDocs;
                foreach (ScoreDoc hit in hits)
                {
                    int idValue = docIDToFieldId[hit.Doc];
                    GroupDoc gd = groupDocs[idValue];
                    AssertEquals(gd.id, idValue);
                    seenIDs.Add(idValue);
                    AssertTrue(gd.score == 0.0);
                    gd.score = hit.Score;
                }
            }

            // make sure all groups were seen across the hits
            AssertEquals(groupDocs.Length, seenIDs.Count);

            // make sure scores are sane
            foreach (GroupDoc gd in groupDocs)
            {
                AssertTrue(float.IsFinite(gd.score));
                AssertTrue(gd.score >= 0.0);
            }

            for (int searchIter = 0; searchIter < 100; searchIter++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: searchIter=" + searchIter);
                }

                string searchTerm = "real" + Random().NextInt(3);
                bool sortByScoreOnly = Random().NextBoolean();
                Sort sortWithinGroup = GetRandomSort(sortByScoreOnly);
                int[] expectedGroupHeads = CreateExpectedGroupHeads(searchTerm, groupDocs, sortWithinGroup, sortByScoreOnly, fieldIdToDocID);
                int[] actualGroupHeads = SearchRandomGroupHeads(s, "group", sortWithinGroup, new TermQuery(new Term("content", searchTerm)), r.MaxDoc, out _, out string collectorName);
                // The actual group heads contains Lucene ids. Need to change them into our id value.
                for (int i = 0; i < actualGroupHeads.Length; i++)
                {
                    actualGroupHeads[i] = docIDToFieldId[actualGroupHeads[i]];
                }
                // Allows us the easily iterate and assert the actual and expected results.
                Arrays.Sort(expectedGroupHeads);
                Arrays.Sort(actualGroupHeads);

                if (Verbose)
                {
                    JavaSystem.Out.Println("CollectorManager: " + collectorName);
                    JavaSystem.Out.Println("Sort within group: " + sortWithinGroup);
                    JavaSystem.Out.Println("Num group: " + numGroups);
                    JavaSystem.Out.Println("Num doc: " + numDocs);
                    JavaSystem.Out.Println("\n=== Expected: \n");
                    foreach (int expectedDocId in expectedGroupHeads)
                    {
                        GroupDoc expectedGroupDoc = groupDocs[expectedDocId];
                        string expectedGroup = expectedGroupDoc.group == null ? null : expectedGroupDoc.group.Utf8ToString();
                        JavaSystem.Out.Printf(Locale.Root, "Group:%10s score%5f Sort1:%10s Sort2:%10s Sort3:%10s doc:%5d%n", expectedGroup, expectedGroupDoc.score, expectedGroupDoc.sort1.Utf8ToString(), expectedGroupDoc.sort2.Utf8ToString(), expectedGroupDoc.sort3.Utf8ToString(), expectedDocId);
                    }

                    JavaSystem.Out.Println("\n=== Actual: \n");
                    foreach (int actualDocId in actualGroupHeads)
                    {
                        GroupDoc actualGroupDoc = groupDocs[actualDocId];
                        string actualGroup = actualGroupDoc.group == null ? null : actualGroupDoc.group.Utf8ToString();
                        JavaSystem.Out.Printf(Locale.Root, "Group:%10s score%5f Sort1:%10s Sort2:%10s Sort3:%10s doc:%5d%n", actualGroup, actualGroupDoc.score, actualGroupDoc.sort1.Utf8ToString(), actualGroupDoc.sort2.Utf8ToString(), actualGroupDoc.sort3.Utf8ToString(), actualDocId);
                    }

                    JavaSystem.Out.Println("\n===================================================================================");
                }

                AssertArrayEquals(expectedGroupHeads, actualGroupHeads);
            }

            r.Dispose();
            dir.Dispose();
        }
    }

    private bool ArrayContains(int[] expected, int[] actual)
    {
        // in some cases the actual docs aren't sorted by docid. This method expects that.
        Arrays.Sort(actual);
        if (expected.Length != actual.Length)
        {
            return false;
        }

        foreach (int e in expected)
        {
            bool found = false;
            foreach (int a in actual)
            {
                if (e == a)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    private bool OpenBitSetContains(int[] expectedDocs, IBits actual, int maxDoc)
    {
        if (Asserts.Enabled && !(actual is FixedBitSet))
            throw new InvalidOperationException("actualisFixedBitSet");
        if (expectedDocs.Length != ((FixedBitSet)actual).Cardinality())
        {
            return false;
        }

        FixedBitSet expected = new FixedBitSet(maxDoc);
        foreach (int expectedDoc in expectedDocs)
        {
            expected.Set(expectedDoc);
        }

        for (int docId = expected.NextSetBit(0); docId != DocIdSetIterator.NoMoreDocs; docId = docId + 1 >= expected.Length ? DocIdSetIterator.NoMoreDocs : expected.NextSetBit(docId + 1))
        {
            if (!actual.Get(docId))
            {
                return false;
            }
        }

        return true;
    }

    private int[] CreateExpectedGroupHeads(string searchTerm, GroupDoc[] groupDocs, Sort docSort, bool sortByScoreOnly, int[] fieldIdToDocID)
    {
        Dictionary<NullableKey<BytesRef>, IList<GroupDoc>> groupHeads = new Dictionary<NullableKey<BytesRef>, IList<GroupDoc>>();
        foreach (GroupDoc groupDoc in groupDocs)
        {
            if (!groupDoc.content.StartsWith(searchTerm, StringComparison.Ordinal))
            {
                continue;
            }

            if (!groupHeads.TryGetValue(groupDoc.group, out IList<GroupDoc> list))
            {
                list = new List<GroupDoc>();
                list.Add(groupDoc);
                groupHeads[groupDoc.group] = list;
                continue;
            }

            list.Add(groupDoc);
        }

        int[] allGroupHeads = new int[groupHeads.Count];
        int i = 0;
        foreach (NullableKey<BytesRef> groupValue in groupHeads.Keys)
        {
            IList<GroupDoc> docs = groupHeads[groupValue];
            Collections.Sort(docs, GetComparator(docSort, sortByScoreOnly, fieldIdToDocID));
            allGroupHeads[i++] = docs[0].id;
        }

        return allGroupHeads;
    }

    private Sort GetRandomSort(bool scoreOnly)
    {
        IList<SortField> sortFields = new List<SortField>();
        if (Random().NextInt(7) == 2 || scoreOnly)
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
        if (Random().NextBoolean() && !scoreOnly)
        {
            sortFields.Add(new SortField("sort3", SortFieldType.String));
        }
        else if (!scoreOnly)
        {
            sortFields.Add(new SortField("id", SortFieldType.Int));
        }

        return new Sort(sortFields.ToArray());
    }

    private IComparer<GroupDoc> GetComparator(Sort sort, bool sortByScoreOnly, int[] fieldIdToDocID)
    {
        SortField[] sortFields = sort.GetSort();
        return Comparer<GroupDoc>.Create((d1, d2) =>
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
                        cmp = sortByScoreOnly ? fieldIdToDocID[d1.id] - fieldIdToDocID[d2.id] : 0;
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
                else if (sf.Field.Equals("sort3"))
                {
                    cmp = d1.sort3.CompareTo(d2.sort3);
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
        });
    }

    private int[] SearchRandomGroupHeads(IndexSearcher searcher, string groupField, Sort sortWithinGroup, Query query, int maxDoc, out IBits groupHeadsBits)
    {
        return SearchRandomGroupHeads(searcher, groupField, sortWithinGroup, query, maxDoc, out groupHeadsBits, out _);
    }

    private int[] SearchRandomGroupHeads(IndexSearcher searcher, string groupField, Sort sortWithinGroup, Query query, int maxDoc, out IBits groupHeadsBits, out string collectorName)
    {
        if (Random().NextBoolean())
        {
            ValueSource vs = new BytesRefFieldSource(groupField);
            var manager = new AllGroupHeadsCollectorManager<Lucene.Util.Mutable.MutableValue>(() => new ValueSourceGroupSelector(vs, new Dictionary<object, object>()), sortWithinGroup);
            collectorName = manager.GetType().GetSimpleName();
            var result = searcher.Search(query, manager);
            groupHeadsBits = result.RetrieveGroupHeads(maxDoc);
            return result.RetrieveGroupHeads();
        }
        else
        {
            var manager = new AllGroupHeadsCollectorManager<BytesRef>(() => new TermGroupSelector(groupField), sortWithinGroup);
            collectorName = manager.GetType().GetSimpleName();
            var result = searcher.Search(query, manager);
            groupHeadsBits = result.RetrieveGroupHeads(maxDoc);
            return result.RetrieveGroupHeads();
        }
    }

    private void AddGroupField(Document doc, string groupField, string value, DocValuesType valueType)
    {
        Field valuesField = null;
        switch (valueType)
        {
            case DocValuesType.Binary:
                valuesField = new BinaryDocValuesField(groupField, new BytesRef(value));
                break;
            case DocValuesType.Sorted:
                valuesField = new SortedDocValuesField(groupField, new BytesRef(value));
                break;
            case DocValuesType.None:
            case DocValuesType.Numeric:
            case DocValuesType.SortedSet:
            case DocValuesType.SortedNumeric:
            default:
                Fail("unhandled type");
                break;
        }

        doc.Add(valuesField);
    }

    private class GroupDoc
    {
        internal readonly int id;
        internal readonly BytesRef group;
        internal readonly BytesRef sort1;
        internal readonly BytesRef sort2;
        internal readonly BytesRef sort3;
        // content must be "realN ..."
        internal readonly string content;
        internal float score;

        public GroupDoc(int id, BytesRef group, BytesRef sort1, BytesRef sort2, BytesRef sort3, string content)
        {
            this.id = id;
            this.group = group;
            this.sort1 = sort1;
            this.sort2 = sort2;
            this.sort3 = sort3;
            this.content = content;
        }
    }
}
