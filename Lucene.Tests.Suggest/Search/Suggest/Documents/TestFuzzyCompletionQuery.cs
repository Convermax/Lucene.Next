using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Search.Suggest.Documents.TestSuggestField;

namespace Lucene.Search.Suggest.Documents;

public class TestFuzzyCompletionQuery : LuceneTestCase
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

    public virtual void TestFuzzyQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new SuggestField("suggest_field", "suggestion", 2));
        document.Add(new SuggestField("suggest_field", "suaggestion", 4));
        document.Add(new SuggestField("suggest_field", "ssuggestion", 1));
        iw.AddDocument(document);
        document = new Document();
        document.Add(new SuggestField("suggest_field", "sugfoo", 1));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new FuzzyCompletionQuery(analyzer, new Term("suggest_field", "sugg"));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 4, false);
        AssertSuggestions(suggest, new Entry("suaggestion", 4 * 2), new Entry("suggestion", 2 * 3), new Entry("sugfoo", 1 * 3), new Entry("ssuggestion", 1 * 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestFuzzyContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "sduggestion", 1, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "sudggestion", 1, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "sugdgestion", 1, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggdestion", 1, "type4"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery query = new ContextQuery(new FuzzyCompletionQuery(analyzer, new Term("suggest_field", "sugge")));
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(query, 5, false);
        AssertSuggestions(suggest, new Entry("suggdestion", "type4", 4), new Entry("suggestion", "type4", 4), new Entry("sugdgestion", "type3", 3), new Entry("sudggestion", "type2", 2), new Entry("sduggestion", "type1", 1));

        reader.Dispose();
        iw.Dispose();
    }

    public virtual void TestFuzzyFilteredContextQuery()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), Dir, IwcWithSuggestField(analyzer, "suggest_field"));
        Document document = new Document();

        document.Add(new ContextSuggestField("suggest_field", "sduggestion", 1, "type1"));
        document.Add(new ContextSuggestField("suggest_field", "sudggestion", 1, "type2"));
        document.Add(new ContextSuggestField("suggest_field", "sugdgestion", 1, "type3"));
        iw.AddDocument(document);

        document = new Document();
        document.Add(new ContextSuggestField("suggest_field", "suggdestion", 1, "type4"));
        document.Add(new ContextSuggestField("suggest_field", "suggestion", 1, "type4"));
        iw.AddDocument(document);

        if (Rarely())
        {
            iw.Commit();
        }

        DirectoryReader reader = iw.GetReader();
        SuggestIndexSearcher suggestIndexSearcher = new SuggestIndexSearcher(reader);
        CompletionQuery fuzzyQuery = new FuzzyCompletionQuery(analyzer, new Term("suggest_field", "sugge"));
        ContextQuery contextQuery = new ContextQuery(fuzzyQuery);
        contextQuery.AddContext("type1", 6);
        contextQuery.AddContext("type3", 2);
        TopSuggestDocs suggest = suggestIndexSearcher.Suggest(contextQuery, 5, false);
        AssertSuggestions(suggest, new Entry("sduggestion", "type1", 1 * (1 + 6)), new Entry("sugdgestion", "type3", 1 * (3 + 2)));

        reader.Dispose();
        iw.Dispose();
    }
}
