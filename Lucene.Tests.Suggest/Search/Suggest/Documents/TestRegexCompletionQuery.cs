using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Search.Suggest.Documents.TestSuggestField;

namespace Lucene.Search.Suggest.Documents;

public class TestRegexCompletionQuery : LuceneTestCase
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

    public virtual void TestRegexQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new SuggestField("suggest_field", "suggestion", 1));
        document.Add(new SuggestField("suggest_field", "asuggestion", 2));
        document.Add(new SuggestField("suggest_field", "ssuggestion", 3));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new SuggestField("suggest_field", "wsuggestion", 4));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        RegexCompletionQuery query = new RegexCompletionQuery(new Term("suggest_field", "[a|w|s]s?ugg"));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggest, new Entry("wsuggestion", 4), new Entry("ssuggestion", 3), new Entry("asuggestion", 2), new Entry("suggestion", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEmptyRegexQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();
        document.Add(new SuggestField("suggest_field", "suggestion1", 1));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        RegexCompletionQuery query = new RegexCompletionQuery(new Term("suggest_field", ""));

        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertEquals(0, suggest.ScoreDocs.Length);

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestSimpleRegexContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "sduggestion", 5, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "sudggestion", 4, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "sugdgestion", 3, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggdestion", 2, "type4"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new RegexCompletionQuery(new Term("suggest_field", "[a|s][d|u|s][u|d|g]"));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("sduggestion", "type1", 5), new Entry("sudggestion", "type2", 4), new Entry("sugdgestion", "type3", 3), new Entry("suggdestion", "type4", 2), new Entry("suggestion", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestRegexContextQueryWithBoost()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "sduggestion", 5, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "sudggestion", 4, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "sugdgestion", 3, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggdestion", 2, "type4"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new RegexCompletionQuery(new Term("suggest_field", "[a|s][d|u|s][u|g]"));
        ContextQuery contextQuery = new ContextQuery(query);
        contextQuery.AddContext("type1", 6);
        contextQuery.AddContext("type3", 7);
        contextQuery.AddAllContexts();
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(contextQuery, 5, false);
        AssertSuggestions(suggest, new Entry("sduggestion", "type1", 5 * 6), new Entry("sugdgestion", "type3", 3 * 7), new Entry("suggdestion", "type4", 2), new Entry("suggestion", "type4", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestEmptyRegexContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        ContextQuery query = new ContextQuery(new RegexCompletionQuery(new Term("suggest_field", "")));
        query.AddContext("type", 1);

        // Ensure that context queries optimize an empty regex to a fully empty automaton.
        CompletionWeight weight = (CompletionWeight)query.CreateWeight(suggestIndexSearcher, ScoreMode.Complete, 1.0F);
        AssertEquals(0, weight.Automaton.NumStates);

        // Check that there are no suggestions.
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertEquals(0, suggest.ScoreDocs.Length);

        reader.Dispose();
        iw.Dispose();
    }
}
