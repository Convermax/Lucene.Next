using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// Tests <see cref="TermGroupFacetCollectorManager"/>.
/// </summary>
public class TestTermGroupFacetCollectorManager : AbstractGroupingTestCase
{
    public virtual void TestSimple()
    {
        string groupField = "hotel";
        FieldType customType = new FieldType();
        customType.IsStored = true;

        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, config);
        bool useDv = true;

        // 0
        Document doc = new Document();
        AddField(doc, groupField, "a", useDv);
        AddField(doc, "airport", "ams", useDv);
        AddField(doc, "duration", "5", useDv);
        w.AddDocument(doc);

        // 1
        doc = new Document();
        AddField(doc, groupField, "a", useDv);
        AddField(doc, "airport", "dus", useDv);
        AddField(doc, "duration", "10", useDv);
        w.AddDocument(doc);

        // 2
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        AddField(doc, "airport", "ams", useDv);
        AddField(doc, "duration", "10", useDv);
        w.AddDocument(doc);
        w.Commit(); // To ensure a second segment

        // 3
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        AddField(doc, "airport", "ams", useDv);
        AddField(doc, "duration", "5", useDv);
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        AddField(doc, "airport", "ams", useDv);
        AddField(doc, "duration", "5", useDv);
        w.AddDocument(doc);

        IndexSearcher indexSearcher = NewSearcher(w.GetReader());

        IList<GroupedFacetResult.FacetEntry> entries;
        GroupedFacetResult airportResult;

        foreach (int limit in new int[] { 2, 10, 100, int.MaxValue })
        {
            // any of these limits is plenty for the data we have
            int maxOffset = 5;
            airportResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(useDv ? "hotel_dv" : "hotel", useDv ? "airport_dv" : "airport", null, false, int.MaxValue == limit ? limit : maxOffset + limit, 0, false));

            AssertEquals(3, airportResult.TotalCount);
            AssertEquals(0, airportResult.TotalMissingCount);

            entries = airportResult.GetFacetEntries(maxOffset, limit);
            AssertEquals(0, entries.Count);

            entries = airportResult.GetFacetEntries(0, limit);
            AssertEquals(2, entries.Count);
            AssertEquals("ams", entries[0].Value.Utf8ToString());
            AssertEquals(2, entries[0].Count);
            AssertEquals("dus", entries[1].Value.Utf8ToString());
            AssertEquals(1, entries[1].Count);

            entries = airportResult.GetFacetEntries(1, limit);
            AssertEquals(1, entries.Count);
            AssertEquals("dus", entries[0].Value.Utf8ToString());
            AssertEquals(1, entries[0].Count);
        }

        GroupedFacetResult durationResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(useDv ? "hotel_dv" : "hotel", useDv ? "duration_dv" : "duration", null, false, 10, 0, false));
        AssertEquals(4, durationResult.TotalCount);
        AssertEquals(0, durationResult.TotalMissingCount);

        entries = durationResult.GetFacetEntries(0, 10);
        AssertEquals(2, entries.Count);
        AssertEquals("10", entries[0].Value.Utf8ToString());
        AssertEquals(2, entries[0].Count);
        AssertEquals("5", entries[1].Value.Utf8ToString());
        AssertEquals(2, entries[1].Count);

        // 5
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        // missing airport
        if (useDv)
        {
            AddField(doc, "airport", "", useDv);
        }

        AddField(doc, "duration", "5", useDv);
        w.AddDocument(doc);

        // 6
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        AddField(doc, "airport", "bru", useDv);
        AddField(doc, "duration", "10", useDv);
        w.AddDocument(doc);

        // 7
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        AddField(doc, "airport", "bru", useDv);
        AddField(doc, "duration", "15", useDv);
        w.AddDocument(doc);

        // 8
        doc = new Document();
        AddField(doc, groupField, "a", useDv);
        AddField(doc, "airport", "bru", useDv);
        AddField(doc, "duration", "10", useDv);
        w.AddDocument(doc);

        indexSearcher.IndexReader.Dispose();
        indexSearcher = NewSearcher(w.GetReader());
        airportResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(useDv ? "hotel_dv" : "hotel", useDv ? "airport_dv" : "airport", null, !useDv, 3, 0, true));
        entries = airportResult.GetFacetEntries(1, 2);
        AssertEquals(2, entries.Count);
        if (useDv)
        {
            AssertEquals(6, airportResult.TotalCount);
            AssertEquals(0, airportResult.TotalMissingCount);
            AssertEquals("bru", entries[0].Value.Utf8ToString());
            AssertEquals(2, entries[0].Count);
            AssertEquals("", entries[1].Value.Utf8ToString());
            AssertEquals(1, entries[1].Count);
        }
        else
        {
            AssertEquals(5, airportResult.TotalCount);
            AssertEquals(1, airportResult.TotalMissingCount);
            AssertEquals("bru", entries[0].Value.Utf8ToString());
            AssertEquals(2, entries[0].Count);
            AssertEquals("dus", entries[1].Value.Utf8ToString());
            AssertEquals(1, entries[1].Count);
        }

        durationResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(useDv ? "hotel_dv" : "hotel", useDv ? "duration_dv" : "duration", null, false, 10, 2, true));
        AssertEquals(5, durationResult.TotalCount);
        AssertEquals(0, durationResult.TotalMissingCount);

        entries = durationResult.GetFacetEntries(1, 1);
        AssertEquals(1, entries.Count);
        AssertEquals("5", entries[0].Value.Utf8ToString());
        AssertEquals(2, entries[0].Count);

        // 9
        doc = new Document();
        AddField(doc, groupField, "c", useDv);
        AddField(doc, "airport", "bru", useDv);
        AddField(doc, "duration", "15", useDv);
        w.AddDocument(doc);

        // 10
        doc = new Document();
        AddField(doc, groupField, "c", useDv);
        AddField(doc, "airport", "dus", useDv);
        AddField(doc, "duration", "10", useDv);
        w.AddDocument(doc);

        indexSearcher.IndexReader.Dispose();
        indexSearcher = NewSearcher(w.GetReader());
        airportResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(useDv ? "hotel_dv" : "hotel", useDv ? "airport_dv" : "airport", null, false, 10, 0, false));
        entries = airportResult.GetFacetEntries(0, 10);
        if (useDv)
        {
            AssertEquals(8, airportResult.TotalCount);
            AssertEquals(0, airportResult.TotalMissingCount);
            AssertEquals(4, entries.Count);
            AssertEquals("", entries[0].Value.Utf8ToString());
            AssertEquals(1, entries[0].Count);
            AssertEquals("ams", entries[1].Value.Utf8ToString());
            AssertEquals(2, entries[1].Count);
            AssertEquals("bru", entries[2].Value.Utf8ToString());
            AssertEquals(3, entries[2].Count);
            AssertEquals("dus", entries[3].Value.Utf8ToString());
            AssertEquals(2, entries[3].Count);
        }
        else
        {
            AssertEquals(7, airportResult.TotalCount);
            AssertEquals(1, airportResult.TotalMissingCount);
            AssertEquals(3, entries.Count);
            AssertEquals("ams", entries[0].Value.Utf8ToString());
            AssertEquals(2, entries[0].Count);
            AssertEquals("bru", entries[1].Value.Utf8ToString());
            AssertEquals(3, entries[1].Count);
            AssertEquals("dus", entries[2].Value.Utf8ToString());
            AssertEquals(2, entries[2].Count);
        }

        durationResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(useDv ? "hotel_dv" : "hotel", useDv ? "duration_dv" : "duration", "1", false, 10, 0, true));
        AssertEquals(5, durationResult.TotalCount);
        AssertEquals(0, durationResult.TotalMissingCount);

        entries = durationResult.GetFacetEntries(0, 10);
        AssertEquals(2, entries.Count);
        AssertEquals("10", entries[0].Value.Utf8ToString());
        AssertEquals(3, entries[0].Count);
        AssertEquals("15", entries[1].Value.Utf8ToString());
        AssertEquals(2, entries[1].Count);

        w.Dispose();
        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMVGroupedFacetingWithDeletes()
    {
        string groupField = "hotel";
        FieldType customType = new FieldType();
        customType.IsStored = true;

        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        bool useDv = true;

        // Cannot assert this since we use NoMergePolicy:
        w.SetDoRandomForceMergeAssert(false);

        // 0
        Document doc = new Document();
        doc.Add(new StringField("x", "x", Field.Store.No));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        AddField(doc, groupField, "a", useDv);
        doc.Add(new SortedSetDocValuesField("airport", new BytesRef("ams")));
        w.AddDocument(doc);

        w.Commit();
        w.DeleteDocuments(new TermQuery(new Term("airport", "ams")));

        // 2
        doc = new Document();
        AddField(doc, groupField, "a", useDv);
        doc.Add(new SortedSetDocValuesField("airport", new BytesRef("ams")));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        AddField(doc, groupField, "a", useDv);
        doc.Add(new SortedSetDocValuesField("airport", new BytesRef("dus")));
        w.AddDocument(doc);

        // 4
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        doc.Add(new SortedSetDocValuesField("airport", new BytesRef("ams")));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        doc.Add(new SortedSetDocValuesField("airport", new BytesRef("ams")));
        w.AddDocument(doc);

        // 6
        doc = new Document();
        AddField(doc, groupField, "b", useDv);
        doc.Add(new SortedSetDocValuesField("airport", new BytesRef("ams")));
        w.AddDocument(doc);
        w.Commit();

        // 7
        doc = new Document();
        doc.Add(new StringField("x", "x", Field.Store.No));
        w.AddDocument(doc);
        w.Commit();

        w.Dispose();
        IndexSearcher indexSearcher = NewSearcher(DirectoryReader.Open(dir));
        GroupedFacetResult airportResult = indexSearcher.Search(MatchAllDocsQuery.Instance, CreateRandomCollectorManager(groupField + "_dv", "airport", null, true, 10, 0, false));
        AssertEquals(3, airportResult.TotalCount);
        AssertEquals(1, airportResult.TotalMissingCount);

        IList<GroupedFacetResult.FacetEntry> entries = airportResult.GetFacetEntries(0, 10);
        AssertEquals(2, entries.Count);
        AssertEquals("ams", entries[0].Value.Utf8ToString());
        AssertEquals(2, entries[0].Count);
        AssertEquals("dus", entries[1].Value.Utf8ToString());
        AssertEquals(1, entries[1].Count);

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private void AddField(Document doc, string field, string value, bool canUseIDV)
    {
        if (Asserts.Enabled && !canUseIDV)
            throw new InvalidOperationException("canUseIDV");
        doc.Add(new SortedDocValuesField(field + "_dv", new BytesRef(value)));
    }

    public virtual void TestRandom()
    {
        Random random = Random();
        int numberOfRuns = AtLeast(1);
        for (int indexIter = 0; indexIter < numberOfRuns; indexIter++)
        {
            bool multipleFacetsPerDocument = random.NextBoolean();
            IndexContext context = CreateIndexContext(multipleFacetsPerDocument);
            IndexSearcher searcher = NewSearcher(context.indexReader);

            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: searcher=" + searcher);
            }

            for (int searchIter = 0; searchIter < 100; searchIter++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: searchIter=" + searchIter);
                }

                string searchTerm = context.contentStrings[random.NextInt(context.contentStrings.Length)];
                int limit = random.NextInt(context.facetValues.Count);
                int offset = random.NextInt(context.facetValues.Count - limit);
                int size = offset + limit;
                int minCount = random.NextBoolean() ? 0 : random.NextInt(1 + context.facetWithMostGroups / 10);
                bool orderByCount = random.NextBoolean();
                string randomStr = GetFromSet(context.facetValues, random.NextInt(context.facetValues.Count));
                string facetPrefix;
                if (randomStr == null)
                {
                    facetPrefix = null;
                }
                else
                {
                    int codePointLen = randomStr.CodePointCount(0, randomStr.Length);
                    int randomLen = random.NextInt(codePointLen);
                    if (codePointLen == randomLen - 1)
                    {
                        facetPrefix = null;
                    }
                    else
                    {
                        int end = randomStr.OffsetByCodePoints(0, randomLen);
                        facetPrefix = random.NextBoolean() ? null : randomStr.Substring(end);
                    }
                }

                ExpectedFacetResult expectedFacetResult = CreateExpectedFacetResult(searchTerm, context, offset, limit, minCount, orderByCount, facetPrefix);
                GroupedFacetResult actualFacetResult = searcher.Search(new TermQuery(new Term("content", searchTerm)), CreateRandomCollectorManager("group", "facet", facetPrefix, multipleFacetsPerDocument, size, minCount, orderByCount));

                IList<GroupedFacetResult.FacetEntry> expectedFacetEntries = expectedFacetResult.FacetEntries;
                IList<GroupedFacetResult.FacetEntry> actualFacetEntries = actualFacetResult.GetFacetEntries(offset, limit);

                if (Verbose)
                {
                    JavaSystem.Out.Println("Collector: TermGroupFacetCollectorManager");
                    JavaSystem.Out.Println("Num group: " + context.numGroups);
                    JavaSystem.Out.Println("Num doc: " + context.numDocs);
                    JavaSystem.Out.Println("Index iter: " + indexIter);
                    JavaSystem.Out.Println("multipleFacetsPerDocument: " + JavaText.Format(multipleFacetsPerDocument));
                    JavaSystem.Out.Println("Search iter: " + searchIter);

                    JavaSystem.Out.Println("Search term: " + searchTerm);
                    JavaSystem.Out.Println("Min count: " + minCount);
                    JavaSystem.Out.Println("Facet offset: " + offset);
                    JavaSystem.Out.Println("Facet limit: " + limit);
                    JavaSystem.Out.Println("Facet prefix: " + facetPrefix);
                    JavaSystem.Out.Println("Order by count: " + JavaText.Format(orderByCount));

                    JavaSystem.Out.Println("\n=== Expected: \n");
                    JavaSystem.Out.Println("Total count " + expectedFacetResult.TotalCount);
                    JavaSystem.Out.Println("Total missing count " + expectedFacetResult.TotalMissingCount);
                    int counter = 0;
                    foreach (GroupedFacetResult.FacetEntry expectedFacetEntry in expectedFacetEntries)
                    {
                        JavaSystem.Out.Printf(Locale.Root, "%d. Expected facet value %s with count %d%n", counter++, expectedFacetEntry.Value.Utf8ToString(), expectedFacetEntry.Count);
                    }

                    JavaSystem.Out.Println("\n=== Actual: \n");
                    JavaSystem.Out.Println("Total count " + actualFacetResult.TotalCount);
                    JavaSystem.Out.Println("Total missing count " + actualFacetResult.TotalMissingCount);
                    counter = 0;
                    foreach (GroupedFacetResult.FacetEntry actualFacetEntry in actualFacetEntries)
                    {
                        JavaSystem.Out.Printf(Locale.Root, "%d. Actual facet value %s with count %d%n", counter++, actualFacetEntry.Value.Utf8ToString(), actualFacetEntry.Count);
                    }

                    JavaSystem.Out.Println("\n===================================================================================");
                }

                AssertEquals(expectedFacetResult.TotalCount, actualFacetResult.TotalCount);
                AssertEquals(expectedFacetResult.TotalMissingCount, actualFacetResult.TotalMissingCount);
                AssertEquals(expectedFacetEntries.Count, actualFacetEntries.Count);
                for (int i = 0; i < expectedFacetEntries.Count; i++)
                {
                    GroupedFacetResult.FacetEntry expectedFacetEntry = expectedFacetEntries[i];
                    GroupedFacetResult.FacetEntry actualFacetEntry = actualFacetEntries[i];
                    AssertEquals("i=" + i + ": " + expectedFacetEntry.Value.Utf8ToString() + " != " + actualFacetEntry.Value.Utf8ToString(), expectedFacetEntry.Value, actualFacetEntry.Value);
                    AssertEquals("i=" + i + ": " + expectedFacetEntry.Count + " != " + actualFacetEntry.Count, expectedFacetEntry.Count, actualFacetEntry.Count);
                }
            }

            context.indexReader.Dispose();
            context.dir.Dispose();
        }
    }

    private IndexContext CreateIndexContext(bool multipleFacetValuesPerDocument)
    {
        Random random = Random();
        int numDocs = TestUtil.NextInt(random, 138, 1145) * RandomMultiplier;
        int numGroups = TestUtil.NextInt(random, 1, numDocs / 4);
        int numFacets = TestUtil.NextInt(random, 1, numDocs / 6);

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numDocs=" + numDocs + " numGroups=" + numGroups);
        }

        IList<string> groups = new List<string>();
        for (int i = 0; i < numGroups; i++)
        {
            groups.Add(GenerateRandomNonEmptyString());
        }

        IList<string> facetValues = new List<string>();
        for (int i = 0; i < numFacets; i++)
        {
            facetValues.Add(GenerateRandomNonEmptyString());
        }

        string[] contentBrs = new string[TestUtil.NextInt(random, 2, 20)];
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: create fake content");
        }

        for (int contentIDX = 0; contentIDX < contentBrs.Length; contentIDX++)
        {
            contentBrs[contentIDX] = GenerateRandomNonEmptyString();
            if (Verbose)
            {
                JavaSystem.Out.Println("  content=" + contentBrs[contentIDX]);
            }
        }

        Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(random, dir, NewIndexWriterConfig(new MockAnalyzer(random)));
        Document doc = new Document();
        Document docNoGroup = new Document();
        Document docNoFacet = new Document();
        Document docNoGroupNoFacet = new Document();
        Field group = NewStringField("group", "", Field.Store.No);
        Field groupDc = new SortedDocValuesField("group", new BytesRef());
        doc.Add(groupDc);
        docNoFacet.Add(groupDc);
        doc.Add(group);
        docNoFacet.Add(group);
        Field[] facetFields;
        if (multipleFacetValuesPerDocument == false)
        {
            facetFields = new Field[2];
            facetFields[0] = NewStringField("facet", "", Field.Store.No);
            doc.Add(facetFields[0]);
            docNoGroup.Add(facetFields[0]);
            facetFields[1] = new SortedDocValuesField("facet", new BytesRef());
            doc.Add(facetFields[1]);
            docNoGroup.Add(facetFields[1]);
        }
        else
        {
            facetFields = multipleFacetValuesPerDocument ? new Field[2 + random.NextInt(6)] : new Field[1];
            for (int i = 0; i < facetFields.Length; i++)
            {
                facetFields[i] = new SortedSetDocValuesField("facet", new BytesRef());
                doc.Add(facetFields[i]);
                docNoGroup.Add(facetFields[i]);
            }
        }

        Field content = NewStringField("content", "", Field.Store.No);
        doc.Add(content);
        docNoGroup.Add(content);
        docNoFacet.Add(content);
        docNoGroupNoFacet.Add(content);

        TreeSet<string> uniqueFacetValues = new TreeSet<string>(Comparer<string>.Create((a, b) =>
        {
            if (a == b)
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
                return string.CompareOrdinal(a, b);
            }
        }));
        Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>> searchTermToFacetToGroups = new Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>>();
        int facetWithMostGroups = 0;
        for (int i = 0; i < numDocs; i++)
        {
            string groupValue;
            if (random.NextInt(24) == 17)
            {
                // So we test the "doc doesn't have the group'd
                // field" case:
                groupValue = "";
            }
            else
            {
                groupValue = groups[random.NextInt(groups.Count)];
            }

            string contentStr = contentBrs[random.NextInt(contentBrs.Length)];
            if (!searchTermToFacetToGroups.ContainsKey(contentStr))
            {
                searchTermToFacetToGroups[contentStr] = new Dictionary<NullableKey<string>, HashSet<string>>();
            }

            Dictionary<NullableKey<string>, HashSet<string>> facetToGroups = searchTermToFacetToGroups[contentStr];

            IList<string> facetVals = new List<string>();
            if (multipleFacetValuesPerDocument == false)
            {
                string facetValue = facetValues[random.NextInt(facetValues.Count)];
                uniqueFacetValues.Add(facetValue);
                if (!facetToGroups.TryGetValue(facetValue, out HashSet<string> groupsInFacet))
                {
                    facetToGroups[facetValue] = groupsInFacet = new HashSet<string>();
                }
                groupsInFacet.Add(groupValue);
                if (groupsInFacet.Count > facetWithMostGroups)
                {
                    facetWithMostGroups = groupsInFacet.Count;
                }

                facetFields[0].SetStringValue(facetValue);
                facetFields[1].SetBytesValue(new BytesRef(facetValue));
                facetVals.Add(facetValue);
            }
            else
            {
                foreach (Field facetField in facetFields)
                {
                    string facetValue = facetValues[random.NextInt(facetValues.Count)];
                    uniqueFacetValues.Add(facetValue);
                    if (!facetToGroups.TryGetValue(facetValue, out HashSet<string> groupsInFacet))
                    {
                        facetToGroups[facetValue] = groupsInFacet = new HashSet<string>();
                    }
                    groupsInFacet.Add(groupValue);
                    if (groupsInFacet.Count > facetWithMostGroups)
                    {
                        facetWithMostGroups = groupsInFacet.Count;
                    }

                    facetField.SetBytesValue(new BytesRef(facetValue));
                    facetVals.Add(facetValue);
                }
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  doc content=" + contentStr + " group=" + (groupValue == null ? "null" : groupValue) + " facetVals=" + facetVals);
            }

            if (groupValue != null)
            {
                groupDc.SetBytesValue(new BytesRef(groupValue));
                group.SetStringValue(groupValue);
            }
            else
            {
                // TODO: not true
                // DV cannot have missing values:
                groupDc.SetBytesValue(new BytesRef());
            }

            content.SetStringValue(contentStr);
            if (groupValue == null && facetVals.IsEmpty())
            {
                writer.AddDocument(docNoGroupNoFacet);
            }
            else if (facetVals.IsEmpty())
            {
                writer.AddDocument(docNoFacet);
            }
            else if (groupValue == null)
            {
                writer.AddDocument(docNoGroup);
            }
            else
            {
                writer.AddDocument(doc);
            }
        }

        DirectoryReader reader = writer.GetReader();
        writer.Dispose();

        return new IndexContext(searchTermToFacetToGroups, reader, numDocs, dir, facetWithMostGroups, numGroups, contentBrs, uniqueFacetValues);
    }

    private ExpectedFacetResult CreateExpectedFacetResult(string searchTerm, IndexContext context, int offset, int limit, int minCount, bool orderByCount, string facetPrefix)
    {
        if (!context.searchTermToFacetGroups.TryGetValue(searchTerm, out Dictionary<NullableKey<string>, HashSet<string>> facetGroups))
        {
            facetGroups = new Dictionary<NullableKey<string>, HashSet<string>>();
        }

        int totalCount = 0;
        int totalMissCount = 0;
        ICollection<string> facetValues;
        if (facetPrefix != null)
        {
            facetValues = new HashSet<string>();
            foreach (string facetValue in context.facetValues)
            {
                if (facetValue != null && facetValue.StartsWith(facetPrefix, StringComparison.Ordinal))
                {
                    facetValues.Add(facetValue);
                }
            }
        }
        else
        {
            facetValues = context.facetValues;
        }

        IList<GroupedFacetResult.FacetEntry> entries = new List<GroupedFacetResult.FacetEntry>(facetGroups.Count);
        // also includes facets with count 0
        foreach (string facetValue in facetValues)
        {
            if (facetValue == null)
            {
                continue;
            }

            facetGroups.TryGetValue(facetValue, out HashSet<string> groups);
            int count = groups != null ? groups.Count : 0;
            if (count >= minCount)
            {
                entries.Add(new GroupedFacetResult.FacetEntry(new BytesRef(facetValue), count));
            }

            totalCount += count;
        }

        // Only include null count when no facet prefix is specified
        if (facetPrefix == null)
        {
            if (facetGroups.TryGetValue(null, out HashSet<string> groups))
            {
                totalMissCount = groups.Count;
            }
        }

        Collections.Sort(entries, Comparer<GroupedFacetResult.FacetEntry>.Create((a, b) =>
        {
            if (orderByCount)
            {
                int cmp = b.Count - a.Count;
                if (cmp != 0)
                {
                    return cmp;
                }
            }

            return a.Value.CompareTo(b.Value);
        }));

        int endOffset = offset + limit;
        IList<GroupedFacetResult.FacetEntry> entriesResult;
        if (offset >= entries.Count)
        {
            entriesResult = Collections.EmptyList<GroupedFacetResult.FacetEntry>();
        }
        else if (endOffset >= entries.Count)
        {
            entriesResult = entries.SubList(offset, entries.Count);
        }
        else
        {
            entriesResult = entries.SubList(offset, endOffset);
        }

        return new ExpectedFacetResult(totalCount, totalMissCount, entriesResult);
    }

    private TermGroupFacetCollectorManager CreateRandomCollectorManager(string groupField, string facetField, string facetPrefix, bool multipleFacetsPerDocument, int size, int minCount, bool orderByCount)
    {
        BytesRef facetPrefixBR = facetPrefix == null ? null : new BytesRef(facetPrefix);
        return new TermGroupFacetCollectorManager(groupField, facetField, multipleFacetsPerDocument, facetPrefixBR, size, minCount, orderByCount);
    }

    private string GetFromSet(ICollection<string> set, int index)
    {
        int currentIndex = 0;
        foreach (string bytesRef in set)
        {
            if (currentIndex++ == index)
            {
                return bytesRef;
            }
        }

        return null;
    }

    private class IndexContext
    {
        internal readonly int numDocs;
        internal readonly DirectoryReader indexReader;
        internal readonly Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>> searchTermToFacetGroups;
        internal readonly TreeSet<string> facetValues;
        internal readonly Directory dir;
        internal readonly int facetWithMostGroups;
        internal readonly int numGroups;
        internal readonly string[] contentStrings;

        public IndexContext(Dictionary<string, Dictionary<NullableKey<string>, HashSet<string>>> searchTermToFacetGroups, DirectoryReader r, int numDocs, Directory dir, int facetWithMostGroups, int numGroups, string[] contentStrings, TreeSet<string> facetValues)
        {
            this.searchTermToFacetGroups = searchTermToFacetGroups;
            this.indexReader = r;
            this.numDocs = numDocs;
            this.dir = dir;
            this.facetWithMostGroups = facetWithMostGroups;
            this.numGroups = numGroups;
            this.contentStrings = contentStrings;
            this.facetValues = facetValues;
        }
    }

    private record ExpectedFacetResult(int TotalCount, int TotalMissingCount, IList<GroupedFacetResult.FacetEntry> FacetEntries)
    {
    }
}
