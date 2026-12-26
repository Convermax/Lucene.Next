using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.Suggest.Documents.TestSuggestField;

namespace Lucene.Search.Suggest.Documents;

public class TestContextQuery : LuceneTestCase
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

    public virtual void TestIllegalInnerQuery()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new ContextQuery(new ContextQuery(new PrefixCompletionQuery(new MockAnalyzer(Random()), new Term("suggest_field", "sugg"))));
        });
        AssertTrue(expected.Message.Contains(typeof(ContextQuery).GetSimpleName()));
    }

    public virtual void TestSimpleContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 8, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 7, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 6, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 5, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type1", 1);
        query.AddContext("type2", 2);
        query.AddContext("type3", 3);
        query.AddContext("type4", 4);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion4", "type4", 5 * 4), new Entry("suggestion3", "type3", 6 * 3), new Entry("suggestion2", "type2", 7 * 2), new Entry("suggestion1", "type1", 8 * 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestContextQueryOnSuggestField()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new SuggestField("suggest_field", "abc", 3));
        document.Add(new SuggestField("suggest_field", "abd", 4));
        document.Add(new SuggestField("suggest_field", "The Foo Fighters", 2));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new SuggestField("suggest_field", "abcdd", 5));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "ab")));
        InvalidOperationException expected = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            suggestIndexSearcher.Suggest(query, 4, false);
        });
        AssertTrue(expected.Message.Contains("SuggestField"));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestNonExactContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type", 1, false);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4), new Entry("suggestion2", "type2", 3), new Entry("suggestion3", "type3", 2), new Entry("suggestion4", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestContextPrecedenceBoost()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "typetype"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type", 1);
        query.AddContext("typetype", 2);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "typetype", 4 * 2), new Entry("suggestion2", "type", 3 * 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEmptyContext()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion_no_ctx", 4));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion_no_ctx", null, 4), new Entry("suggestion", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEmptyContextWithBoosts()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);

        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type4", 10);
        query.AddAllContexts();
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion4", "type4", 1 * 10), new Entry("suggestion1", null, 4), new Entry("suggestion2", null, 3), new Entry("suggestion3", null, 2));
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestSameSuggestionMultipleContext()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion", 4, "type1", "type2", "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type1", 10);
        query.AddContext("type2", 2);
        query.AddContext("type3", 3);
        query.AddContext("type4", 4);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion", "type1", 4 * 10), new Entry("suggestion", "type3", 4 * 3), new Entry("suggestion", "type2", 4 * 2), new Entry("suggestion", "type4", 1 * 4));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestMixedContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type1", 7);
        query.AddContext("type2", 6);
        query.AddAllContexts();
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4 * 7), new Entry("suggestion2", "type2", 3 * 6), new Entry("suggestion3", "type3", 2), new Entry("suggestion4", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestFilteringContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type3", 3);
        query.AddContext("type4", 4);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion3", "type3", 2 * 3), new Entry("suggestion4", "type4", 1 * 4));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestContextQueryRewrite()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg"));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4), new Entry("suggestion2", "type2", 3), new Entry("suggestion3", "type3", 2), new Entry("suggestion4", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestMultiContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 8, "type1", "type3"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 7, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 6, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 5, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        query.AddContext("type1", 1);
        query.AddContext("type2", 2);
        query.AddContext("type3", 3);
        query.AddContext("type4", 4);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type3", 8 * 3), new Entry("suggestion4", "type4", 5 * 4), new Entry("suggestion3", "type3", 6 * 3), new Entry("suggestion2", "type2", 7 * 2), new Entry("suggestion1", "type1", 8 * 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestBigNumberOfContextsQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        for (int i = 1; i < 1001; i++)
        {
            Document document = new Document();
            document.Add(new ContextSuggestField("suggest_field", "suggestion" + i, 1001 - i, "group" + i));
            iw.AddDocument(document);
        }

        iw.Commit();

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        for (int i = 1; i < 1001; i++)
        {
            query.AddContext("group" + i, 1);
        }

        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "group1", 1000), new Entry("suggestion2", "group2", 999), new Entry("suggestion3", "group3", 998), new Entry("suggestion4", "group4", 997), new Entry("suggestion5", "group5", 996));
        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestAllContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "suggestion1", 4, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion2", 3, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion3", 2, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion4", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggest, new Entry("suggestion1", "type1", 4), new Entry("suggestion2", "type2", 3), new Entry("suggestion3", "type3", 2), new Entry("suggestion4", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestRandomContextQueryScoring()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field")))
        {
            int numSuggestions = AtLeast(20);
            int numContexts = AtLeast(5);

            HashSet<int> seenWeights = new HashSet<int>();
            IList<Entry> expectedEntries = new List<Entry>();
            IList<string> contexts = new List<string>();
            for (int i = 1; i <= numContexts; i++)
            {
                string context = TestUtil.RandomSimpleString(Random(), 10) + i;
                contexts.Add(context);
                for (int j = 1; j <= numSuggestions; j++)
                {
                    string suggestion = "sugg_" + TestUtil.RandomSimpleString(Random(), 10) + j;
                    int weight = TestUtil.NextInt(Random(), 1, 1000 * numContexts * numSuggestions);
                    while (seenWeights.Contains(weight))
                    {
                        weight = TestUtil.NextInt(Random(), 1, 1000 * numContexts * numSuggestions);
                    }

                    seenWeights.Add(weight);
                    Document document = new Document();
                    document.Add(new ContextSuggestField("suggest_field", suggestion, weight, context));
                    iw.AddDocument(document);
                    expectedEntries.Add(new Entry(suggestion, context.ToString(), i * weight));
                }

                if (Rarely())
                {
                    iw.Commit();
                }
            }

            Entry[] expectedResults = expectedEntries.ToArray();

            ArrayUtil.IntroSort(expectedResults, new AnonymousComparator());

            using (DirectoryReader reader = iw.GetReader())
            {
                SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
                ContextQuery query = new ContextQuery(new PrefixCompletionQuery(analyzer, new Term("suggest_field", "sugg")));
                for (int i = 0; i < contexts.Count; i++)
                {
                    query.AddContext(contexts[i], i + 1);
                }

                TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 4, false);
                AssertSuggestions(suggest, ArrayUtil.CopyOfSubArray(expectedResults, 0, 4));
            }
        }
    }

    private sealed class AnonymousComparator() : IComparer<Entry>
    {
        public int Compare(Entry o1, Entry o2)
        {
            int cmp = FloatUtils.Compare(o2.value, o1.value);
            if (cmp != 0)
            {
                return cmp;
            }
            else
            {
                return string.CompareOrdinal(o1.output, o2.output);
            }
        }
    }
}
