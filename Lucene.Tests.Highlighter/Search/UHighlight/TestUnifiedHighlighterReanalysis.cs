using Lucene.Index;
using Lucene.Tests.Index;

namespace Lucene.Search.UHighlight;

public class TestUnifiedHighlighterReanalysis : UnifiedHighlighterTestBase
{
    public TestUnifiedHighlighterReanalysis() : base(RandomFieldType(Random()))
    {
    }

    public virtual void TestWithoutIndexSearcher()
    {
        string text = "This is a test. Just a test highlighting without a searcher. Feel free to ignore.";
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "highlighting")), Occur.Should).Add(new TermQuery(new Term("title", "test")), Occur.Should).Build();

        UnifiedHighlighter highlighter = UnifiedHighlighter.BuilderWithoutSearcher(indexAnalyzer).Build();
        string snippet = highlighter.HighlightWithoutSearcher("body", query, text, 1).ToString();

        AssertEquals("Just a test <b>highlighting</b> without a searcher. ", snippet);

        AssertEquals("test single space", " ", highlighter.HighlightWithoutSearcher("body", query, " ", 1));

        AssertEquals("Hello", highlighter.HighlightWithoutSearcher("nonexistent", query, "Hello", 1));
    }

    public virtual void TestIndexSearcherNullness()
    {
        string text = "This is a test. Just a test highlighting without a searcher. Feel free to ignore.";
        Query query = new TermQuery(new Term("body", "highlighting"));

        using (Directory directory = NewDirectory())
        using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), directory))
        using (IndexReader indexReader = indexWriter.GetReader())
        {
            IndexSearcher searcher = NewSearcher(indexReader);
            UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer).Build();
            ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => highlighter.HighlightWithoutSearcher("body", query, text, 1));
        }
    }
}
