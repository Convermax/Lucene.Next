using System.Globalization;
using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Codecs.PerField;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Tests.Analysis.BaseTokenStreamTestCase;
using SuggestScoreDoc = Lucene.Search.Suggest.Documents.TopSuggestDocs.SuggestScoreDoc;

namespace Lucene.Search.Suggest.Documents;

public class TestSuggestField : LuceneTestCase
{
    public Directory Dir;

    public override void SetUp()
    {
        base.SetUp();
        Dir = NewDirectory();
    }

    public override void TearDown()
    {
        Dir?.Dispose();
        base.TearDown();
    }

    public virtual void TestEmptySuggestion()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SuggestField("suggest_field", "", 3));
        AssertTrue(expected.Message.Contains("value", StringComparison.Ordinal));
    }

    public virtual void TestNegativeWeight()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SuggestField("suggest_field", "sugg", -1));
        AssertTrue(expected.Message.Contains("weight", StringComparison.Ordinal));
    }

    public virtual void TestReservedChars()
    {
        CharsRefBuilder charsRefBuilder = new CharsRefBuilder();
        charsRefBuilder.Append("sugg");
        charsRefBuilder.SetCharAt(2, (char)ConcatenateGraphFilter.SepLabel);
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SuggestField("name", charsRefBuilder.ToString(), 1));
        AssertTrue(expected.Message.Contains("[0x1f]", StringComparison.Ordinal));

        charsRefBuilder.SetCharAt(2, (char)CompletionAnalyzer.HoleCharacter);
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SuggestField("name", charsRefBuilder.ToString(), 1));
        AssertTrue(expected.Message.Contains("[0x1e]", StringComparison.Ordinal));

        charsRefBuilder.SetCharAt(2, (char)NRTSuggesterBuilder.EndByte);
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SuggestField("name", charsRefBuilder.ToString(), 1));
        AssertTrue(expected.Message.Contains("[0x0]", StringComparison.Ordinal));
    }

    public virtual void TestEmpty()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "ab"));
        TopSuggestDocs lookupDocs = suggestIndexSearcher.Suggest(query, 3, false);
        AssertEquals(0L, lookupDocs.TotalHits.Value);
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestTokenStream()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        SuggestField suggestField = new SuggestField("field", "input", 1);
        BytesRef surfaceForm = new BytesRef("input");
        MemoryStream byteArrayOutputStream = new MemoryStream();
        using (OutputStreamDataOutput output = new OutputStreamDataOutput(byteArrayOutputStream))
        {
            output.WriteVInt(surfaceForm.Length);
            output.WriteBytes(surfaceForm.Bytes, surfaceForm.Offset, surfaceForm.Length);
            output.WriteVInt(1 + 1);
            output.WriteByte(SuggestField.Type);
        }

        BytesRef payload = new BytesRef(byteArrayOutputStream.ToArray());
        TokenStream stream = new PayloadAttrToTypeAttrFilter(suggestField.GetTokenStream(analyzer, null));
        AssertTokenStreamContents(stream, new string[] { "input" }, null, null, new string[] { payload.Utf8ToString() }, new int[] { 1 }, null, null);

        CompletionAnalyzer completionAnalyzer = new CompletionAnalyzer(analyzer);
        stream = new PayloadAttrToTypeAttrFilter(suggestField.GetTokenStream(completionAnalyzer, null));
        AssertTokenStreamContents(stream, new string[] { "input" }, null, null, new string[] { payload.Utf8ToString() }, new int[] { 1 }, null, null);
    }

    public virtual void TestDupSuggestFieldValues()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(100));
        int[] weights = new int[num];
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            weights[i] = Random().NextInt(int.MaxValue);
            document.Add(new SuggestField("suggest_field", "abc", weights[i]));
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        Entry[] expectedEntries = new Entry[num];
        Arrays.Sort(weights);
        for (int i = 1; i <= num; i++)
        {
            expectedEntries[i - 1] = new Entry("abc", weights[num - i]);
        }

        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc"));
        TopSuggestDocs lookupDocs = suggestIndexSearcher.Suggest(query, num, false);
        AssertSuggestions(lookupDocs, expectedEntries);

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestDeduplication()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = TestUtil.NextInt(Random(), 2, 20);
        int[] weights = new int[num];
        int bestABCWeight = int.MinValue;
        int bestABDWeight = int.MinValue;
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            weights[i] = Random().NextInt(int.MaxValue);
            string suggestValue;
            bool doABC;
            if (i == 0)
            {
                doABC = true;
            }
            else if (i == 1)
            {
                doABC = false;
            }
            else
            {
                doABC = Random().NextBoolean();
            }

            if (doABC)
            {
                suggestValue = "abc";
                bestABCWeight = Math.Max(bestABCWeight, weights[i]);
            }
            else
            {
                suggestValue = "abd";
                bestABDWeight = Math.Max(bestABDWeight, weights[i]);
            }

            document.Add(new SuggestField("suggest_field", suggestValue, weights[i]));
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        Entry[] expectedEntries = new Entry[2];
        if (bestABDWeight > bestABCWeight)
        {
            expectedEntries[0] = new Entry("abd", bestABDWeight);
            expectedEntries[1] = new Entry("abc", bestABCWeight);
        }
        else
        {
            expectedEntries[0] = new Entry("abc", bestABCWeight);
            expectedEntries[1] = new Entry("abd", bestABDWeight);
        }

        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "a"));
        TopSuggestDocsCollector collector = new TopSuggestDocsCollector(2, true);
        suggestIndexSearcher.Suggest(query, collector);
        TopSuggestDocs lookupDocs = collector.Get();
        AssertSuggestions(lookupDocs, expectedEntries);

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestExtremeDeduplication()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = AtLeast(500);
        int bestWeight = int.MinValue;
        for (int i = 0; i < num; i++)
        {
            Document loopDoc = new Document();
            int weight = TestUtil.NextInt(Random(), 10, 100);
            bestWeight = Math.Max(weight, bestWeight);
            loopDoc.Add(new SuggestField("suggest_field", "abc", weight));
            iw.AddDocument(loopDoc);
            if (Rarely())
            {
                iw.Commit();
            }
        }

        Document document = new Document();
        document.Add(new SuggestField("suggest_field", "abd", 7));
        iw.AddDocument(document);

        if (Random().NextBoolean())
        {
            iw.ForceMerge(1);
        }

        DirectoryReader reader = iw.GetReader();
        Entry[] expectedEntries = new Entry[2];
        expectedEntries[0] = new Entry("abc", bestWeight);
        expectedEntries[1] = new Entry("abd", 7);

        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "a"));
        TopSuggestDocsCollector collector = new TopSuggestDocsCollector(2, true);
        suggestIndexSearcher.Suggest(query, collector);
        TopSuggestDocs lookupDocs = collector.Get();
        AssertSuggestions(lookupDocs, expectedEntries);

        reader.Dispose();
        iw.Dispose();
    }

    private static string RandomSimpleString(int numDigits, int maxLen)
    {
        int len = TestUtil.NextInt(Random(), 1, maxLen);
        char[] chars = new char[len];
        for (int j = 0; j < len; j++)
        {
            chars[j] = (char)('a' + Random().NextInt(numDigits));
        }

        return new string(chars);
    }

    public virtual void TestRandom()
    {
        int numDigits = TestUtil.NextInt(Random(), 1, 6);
        HashSet<string> keys = new HashSet<string>();
        int keyCount = TestUtil.NextInt(Random(), 1, 20);
        if (numDigits == 1)
        {
            keyCount = Math.Min(9, keyCount);
        }
        while (keys.Count < keyCount)
        {
            keys.Add(RandomSimpleString(numDigits, 10));
        }

        IList<string> keysList = new List<string>(keys);

        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig iwc = IwcWithSuggestField(analyzer, "suggest_field");
        // we rely on docID order:
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, iwc);
        int docCount = TestUtil.NextInt(Random(), 1, 200);
        Entry[] docs = new Entry[docCount];
        for (int i = 0; i < docCount; i++)
        {
            int weight = Random().NextInt(40);
            string key = keysList[Random().NextInt(keyCount)];
            // System.out.println("KEY: " + key);
            docs[i] = new Entry(key, null, weight, i);
            Document doc = new Document();
            doc.Add(new SuggestField("suggest_field", key, weight));
            iw.AddDocument(doc);
            if (Usually())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher searcher = new SuggestIndexSearcher(reader);

        int iters = AtLeast(200);
        for (int iter = 0; iter < iters; iter++)
        {
            string prefix = RandomSimpleString(numDigits, 2);
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: prefix=" + prefix);
            }

            // slow but hopefully correct suggester:
            IList<Entry> expected = new List<Entry>();
            foreach (Entry doc in docs)
            {
                if (doc.output.StartsWith(prefix, StringComparison.Ordinal))
                {
                    expected.Add(doc);
                }
            }

            Collections.Sort(expected, Comparer<Entry>.Create((a, b) =>
            {
                // sort by higher score:
                int cmp = FloatUtils.Compare(b.value, a.value);
                if (cmp == 0)
                {
                    // tie-break by completion key
                    cmp = Lookup.CharsequenceComparator.Compare(a.output, b.output);
                    if (cmp == 0)
                    {
                        // prefer smaller doc id, in case of a tie
                        cmp = (a.id).CompareTo(b.id);
                    }
                }

                return cmp;
            }));

            bool dedup = Random().NextBoolean();
            if (dedup)
            {
                IList<Entry> deduped = new List<Entry>();
                HashSet<string> seen = new HashSet<string>();
                foreach (Entry entry in expected)
                {
                    if (seen.Contains(entry.output) == false)
                    {
                        seen.Add(entry.output);
                        deduped.Add(entry);
                    }
                }

                expected = deduped;
            }

            // TODO: re-enable this, except something is buggy about tie breaks at the topN threshold now:
            // int topN = TestUtil.nextInt(random(), 1, docCount+10);
            int topN = docCount;

            if (Verbose)
            {
                if (dedup)
                {
                    JavaSystem.Out.Println("  expected (dedup'd) topN=" + topN + ":");
                }
                else
                {
                    JavaSystem.Out.Println("  expected topN=" + topN + ":");
                }

                for (int i = 0; i < expected.Count; i++)
                {
                    if (i >= topN)
                    {
                        JavaSystem.Out.Println("    leftover: " + i + ": " + expected[i]);
                    }
                    else
                    {
                        JavaSystem.Out.Println("    " + i + ": " + expected[i]);
                    }
                }
            }

            expected = expected.SubList(0, Math.Min(topN, expected.Count));

            PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", prefix));
            TopSuggestDocsCollector collector = new TopSuggestDocsCollector(topN, dedup);
            searcher.Suggest(query, collector);
            TopSuggestDocs actual = collector.Get();
            if (Verbose)
            {
                JavaSystem.Out.Println("  actual:");
                SuggestScoreDoc[] suggestScoreDocs = (SuggestScoreDoc[])actual.ScoreDocs;
                for (int i = 0; i < suggestScoreDocs.Length; i++)
                {
                    JavaSystem.Out.Println("    " + i + ": " + suggestScoreDocs[i]);
                }
            }

            AssertSuggestions(actual, expected.ToArray());
        }

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestNRTDeletedDocFiltering()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        // using IndexWriter instead of RandomIndexWriter
        IndexWriter iw = new IndexWriter(Dir, IwcWithSuggestField(analyzer, "suggest_field"));

        int num = Math.Min(1000, AtLeast(10));

        int numLive = 0;
        IList<Entry> expectedEntries = new List<Entry>();
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, num - i));
            if (i % 2 == 0)
            {
                document.Add(NewStringField("str_field", "delete", Field.Store.Yes));
            }
            else
            {
                numLive++;
                expectedEntries.Add(new Entry("abc_" + i, num - i));
                document.Add(NewStringField("str_field", "no_delete", Field.Store.Yes));
            }

            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        iw.DeleteDocuments(new Term("str_field", "delete"));

        DirectoryReader reader = DirectoryReader.Open(iw);
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, numLive, false);
        AssertSuggestions(suggest, expectedEntries.ToArray());

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestSuggestOnAllFilteredDocuments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(10));
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, i));
            document.Add(NewStringField("str_fld", "deleted", Field.Store.No));
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        BitsProducer filter = new AnonymousBitsProducer();
        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        // no random access required;
        // calling suggest with filter that does not match any documents should early terminate
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"), filter);
        TopSuggestDocs suggest = indexSearcher.Suggest(query, num, false);
        AssertEquals(0L, suggest.TotalHits.Value);
        reader.Dispose();
        iw.Dispose();
    }

    private sealed class AnonymousBitsProducer() : BitsProducer
    {
        public override IBits GetBits(LeafReaderContext context)
        {
            return new IBits.MatchNoBits(context.Reader.MaxDoc);
        }
    }

    public virtual void TestSuggestOnAllDeletedDocuments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        // using IndexWriter instead of RandomIndexWriter
        IndexWriter iw = new IndexWriter(Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(10));
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, i));
            document.Add(NewStringField("delete", "delete", Field.Store.No));
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        iw.DeleteDocuments(new Term("delete", "delete"));

        DirectoryReader reader = DirectoryReader.Open(iw);
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, num, false);
        AssertEquals(0L, suggest.TotalHits.Value);

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestSuggestOnMostlyDeletedDocuments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        // using IndexWriter instead of RandomIndexWriter
        IndexWriter iw = new IndexWriter(Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(10));
        for (int i = 1; i <= num; i++)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, i));
            document.Add(new StoredField("weight_fld", i));
            document.Add(new IntPoint("weight_fld", i));
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        iw.DeleteDocuments(IntPoint.NewRangeQuery("weight_fld", 2, int.MaxValue));

        DirectoryReader reader = DirectoryReader.Open(iw);
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, 1, false);
        AssertSuggestions(suggest, new Entry("abc_1", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestMultipleSuggestFieldsPerDoc()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "sug_field_1", "sug_field_2"));

        Document document = new Document();
        document.Add(new SuggestField("sug_field_1", "apple", 4));
        document.Add(new SuggestField("sug_field_2", "april", 3));
        iw.AddDocument(document);
        document = new Document();
        document.Add(new SuggestField("sug_field_1", "aples", 3));
        document.Add(new SuggestField("sug_field_2", "apartment", 2));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();

        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("sug_field_1", "ap"));
        TopSuggestDocs suggestDocs1 = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggestDocs1, new Entry("apple", 4), new Entry("aples", 3));
        query = new PrefixCompletionQuery(analyzer, new Term("sug_field_2", "ap"));
        TopSuggestDocs suggestDocs2 = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggestDocs2, new Entry("april", 3), new Entry("apartment", 2));

        // check that the doc ids are consistent
        for (int i = 0; i < suggestDocs1.ScoreDocs.Length; i++)
        {
            AssertEquals(suggestDocs1.ScoreDocs[i].Doc, suggestDocs2.ScoreDocs[i].Doc);
        }

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEarlyTermination()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(10));

        // have segments of 4 documents
        // with descending suggestion weights
        // suggest should early terminate for
        // segments with docs having lower suggestion weights
        for (int i = num; i > 0; i--)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, i));
            iw.AddDocument(document);
            if (i % 4 == 0)
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, 1, false);
        AssertSuggestions(suggest, new Entry("abc_" + num, num));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestMultipleSegments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        int num = Math.Min(1000, AtLeast(10));
        IList<Entry> entries = new List<Entry>();

        // ensure at least some segments have no suggest field
        for (int i = num; i > 0; i--)
        {
            Document document = new Document();
            if (Random().NextInt(4) == 1)
            {
                document.Add(new SuggestField("suggest_field", "abc_" + i, i));
                entries.Add(new Entry("abc_" + i, i));
            }

            document.Add(new StoredField("weight_fld", i));
            iw.AddDocument(document);
            if (Usually())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, entries.IsEmpty() ? 1 : entries.Count, false);
        AssertSuggestions(suggest, entries.ToArray());

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestReturnedDocID()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));

        int num = Math.Min(1000, AtLeast(10));
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            document.Add(new SuggestField("suggest_field", "abc_" + i, num));
            document.Add(new StoredField("int_field", i));
            iw.AddDocument(document);

            if (Random().NextBoolean())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "abc_"));
        TopSuggestDocs suggest = indexSearcher.Suggest(query, num, false);
        AssertEquals(num, suggest.TotalHits.Value);
        StoredFields storedFields = reader.GetStoredFields();
        foreach (SuggestScoreDoc suggestScoreDoc in suggest.ScoreLookupDocs())
        {
            string key = suggestScoreDoc.Key.ToString();
            AssertTrue(key.StartsWith("abc_", StringComparison.Ordinal));
            string substring = key.Substring(4);
            int fieldValue = int.Parse(substring, CultureInfo.InvariantCulture);
            Document doc = storedFields.GetDocument(suggestScoreDoc.Doc);
            AssertEquals(doc.GetField("int_field").NumericValue.IntValue, fieldValue);
        }

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestScoring()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));

        int num = Math.Min(1000, AtLeast(50));
        string[] prefixes = new string[] { "abc", "bac", "cab" };
        Dictionary<string, int> mappings = new Dictionary<string, int>();
        for (int i = 0; i < num; i++)
        {
            Document document = new Document();
            string suggest = prefixes[i % 3] + TestUtil.RandomSimpleString(Random(), 10) + "_" + i;
            int weight = Random().NextInt(int.MaxValue);
            document.Add(new SuggestField("suggest_field", suggest, weight));
            mappings.Put(suggest, weight);
            iw.AddDocument(document);

            if (Usually())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        foreach (string prefix in prefixes)
        {
            PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", prefix));
            TopSuggestDocs suggest = indexSearcher.Suggest(query, num, false);
            AssertTrue(suggest.TotalHits.Value > 0);
            float topScore = -1;
            foreach (SuggestScoreDoc scoreDoc in suggest.ScoreLookupDocs())
            {
                if (topScore != -1)
                {
                    AssertTrue(topScore >= scoreDoc.Score);
                }

                topScore = scoreDoc.Score;
                AssertEquals(scoreDoc.Score, (float)mappings[scoreDoc.Key.ToString()], 0);
                AssertNotNull(mappings.RemoveAt(scoreDoc.Key.ToString()));
            }
        }

        AssertEquals(0, mappings.Count);
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestRealisticKeys()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        LineFileDocs lineFileDocs = new LineFileDocs(Random());
        int num = Math.Min(1000, AtLeast(50));
        Dictionary<string, int> mappings = new Dictionary<string, int>();
        for (int i = 0; i < num; i++)
        {
            Document document = lineFileDocs.NextDoc();
            string title = document.GetField("title").StringValue;
            int maxLen = Math.Min(title.Length, 500);
            string prefix = title.SubstringFromTo(0, maxLen);
            int weight = Random().NextInt(int.MaxValue);
            if (!mappings.TryGetValue(prefix, out int prevWeight) || prevWeight < weight)
            {
                mappings.Put(prefix, weight);
            }

            Document doc = new Document();
            doc.Add(new SuggestField("suggest_field", prefix, weight));
            iw.AddDocument(doc);

            if (Rarely())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);

        foreach (KeyValuePair<string, int> entry in mappings.GetEntrySet())
        {
            string title = entry.Key;

            PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", title));
            TopSuggestDocs suggest = indexSearcher.Suggest(query, mappings.Count, false);
            AssertTrue(suggest.TotalHits.Value > 0);
            bool matched = false;
            foreach (ScoreDoc scoreDoc in suggest.ScoreDocs)
            {
                matched = FloatUtils.Compare(scoreDoc.Score, (float)entry.Value) == 0;
                if (matched)
                {
                    break;
                }
            }

            AssertTrue("at least one of the entries should have the score", matched);
        }

        lineFileDocs.Dispose();
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestThreads()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field_1", "suggest_field_2", "suggest_field_3"));
        int num = Math.Min(1000, AtLeast(100));
        string prefix1 = "abc1_";
        string prefix2 = "abc2_";
        string prefix3 = "abc3_";
        Entry[] entries1 = new Entry[num];
        Entry[] entries2 = new Entry[num];
        Entry[] entries3 = new Entry[num];
        for (int i = 0; i < num; i++)
        {
            int weight = num - (i + 1);
            entries1[i] = new Entry(prefix1 + weight, weight);
            entries2[i] = new Entry(prefix2 + weight, weight);
            entries3[i] = new Entry(prefix3 + weight, weight);
        }

        for (int i = 0; i < num; i++)
        {
            Document doc = new Document();
            doc.Add(new SuggestField("suggest_field_1", prefix1 + i, i));
            doc.Add(new SuggestField("suggest_field_2", prefix2 + i, i));
            doc.Add(new SuggestField("suggest_field_3", prefix3 + i, i));
            iw.AddDocument(doc);

            if (Rarely())
            {
                iw.Commit();
            }
        }

        DirectoryReader reader = iw.GetReader();
        int numThreads = TestUtil.NextInt(Random(), 2, 7);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CyclicBarrier startingGun = new CyclicBarrier(numThreads + 1);
        CopyOnWriteArrayList<Exception> errors = new CopyOnWriteArrayList<Exception>();
        SuggestIndexSearcher indexSearcher = new SuggestIndexSearcher(reader);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThread(startingGun, analyzer, prefix1, indexSearcher, num, entries1, prefix2, entries2, prefix3, entries3, errors);
            threads[i].Start();
        }

        startingGun.Await();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        AssertTrue(errors.ToString(), errors.IsEmpty());

        reader.Dispose();
        iw.Dispose();
    }

    private sealed class AnonymousThread(CyclicBarrier startingGun, Analyzer analyzer, string prefix1, SuggestIndexSearcher indexSearcher, int num, Entry[] entries1, string prefix2, Entry[] entries2, string prefix3, Entry[] entries3, CopyOnWriteArrayList<Exception> errors) : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                startingGun.Await();
                PrefixCompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field_1", prefix1));
                TopSuggestDocs suggest = indexSearcher.Suggest(query, num, false);
                AssertSuggestions(suggest, entries1);
                query = new PrefixCompletionQuery(analyzer, new Term("suggest_field_2", prefix2));
                suggest = indexSearcher.Suggest(query, num, false);
                AssertSuggestions(suggest, entries2);
                query = new PrefixCompletionQuery(analyzer, new Term("suggest_field_3", prefix3));
                suggest = indexSearcher.Suggest(query, num, false);
                AssertSuggestions(suggest, entries3);
            }
            catch (Exception e)
            {
                errors.Add(e);
            }
        }
    }

    internal class Entry
    {
        internal readonly string output;
        internal readonly float value;
        internal readonly string context;
        internal readonly int id;

        internal Entry(string output, float value) : this(output, null, value)
        {
        }

        internal Entry(string output, string context, float value) : this(output, context, value, -1)
        {
        }

        internal Entry(string output, string context, float value, int id)
        {
            this.output = output;
            this.value = value;
            this.context = context;
            this.id = id;
        }

        public override string ToString()
        {
            return "key=" + output + " score=" + JavaText.Format(value) + " context=" + context + " id=" + id;
        }
    }

    internal static void AssertSuggestions(TopDocs actual, params Entry[] expected)
    {
        SuggestScoreDoc[] suggestScoreDocs = (SuggestScoreDoc[])actual.ScoreDocs;
        for (int i = 0; i < Math.Min(expected.Length, suggestScoreDocs.Length); i++)
        {
            SuggestScoreDoc lookupDoc = suggestScoreDocs[i];
            string msg = "Hit " + i + ": expected: " + ToString(expected[i]) + " but actual: " + ToString(lookupDoc);
            AssertEquals(msg, expected[i].output, lookupDoc.Key.ToString());
            AssertEquals(msg, expected[i].value, lookupDoc.Score, 0);
            AssertEquals(msg, expected[i].context, lookupDoc.Context);
        }

        AssertEquals(expected.Length, suggestScoreDocs.Length);
    }

    private static string ToString(Entry expected)
    {
        return "key:" + expected.output + " score:" + JavaText.Format(expected.value) + " context:" + expected.context;
    }

    private static string ToString(SuggestScoreDoc actual)
    {
        return "key:" + actual.Key.ToString() + " score:" + JavaText.Format(actual.Score) + " context:" + actual.Context;
    }

    internal static IndexWriterConfig IwcWithSuggestField(Analyzer analyzer, params string[] suggestFields)
    {
        return IwcWithSuggestField(analyzer, AsSet(suggestFields));
    }

    internal static IndexWriterConfig IwcWithSuggestField(Analyzer analyzer, HashSet<string> suggestFields)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(Random(), analyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        Codec filterCodec = new AnonymousFilterCodec(suggestFields);
        iwc.Codec = filterCodec;
        return iwc;
    }

    private sealed class AnonymousFilterCodec(HashSet<string> suggestFields) : FilterCodec(TestUtil.GetDefaultCodec().Name, TestUtil.GetDefaultCodec())
    {
        internal readonly PostingsFormat postingsFormat = new Completion104PostingsFormat();

        public override PostingsFormat PostingsFormat => new AnonymousPerFieldPostingsFormat(this, suggestFields);

        private sealed class AnonymousPerFieldPostingsFormat(AnonymousFilterCodec pclass, HashSet<string> suggestFields) : PerFieldPostingsFormat
        {
            public override PostingsFormat GetPostingsFormatForField(string field)
            {
                if (suggestFields.Contains(field))
                {
                    return pclass.postingsFormat;
                }

                return ((PerFieldPostingsFormat)pclass.@delegate.PostingsFormat).GetPostingsFormatForField(field);
            }
        }
    }

    public sealed class PayloadAttrToTypeAttrFilter : TokenFilter
    {
        private readonly IPayloadAttribute payload;
        private readonly ITypeAttribute type;

        internal PayloadAttrToTypeAttrFilter(TokenStream input) : base(input)
        {
            payload = AddAttribute<IPayloadAttribute>();
            type = AddAttribute<ITypeAttribute>();
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                // we move them over so we can assert them more easily in the tests
                type.Type = payload.Payload.Utf8ToString();
                return true;
            }

            return false;
        }
    }
}
