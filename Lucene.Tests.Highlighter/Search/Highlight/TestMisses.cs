using Lucene.Analysis;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Search.Highlight;

public class TestMisses : LuceneTestCase
{
    public virtual void TestTermQuery()
    {
        using (Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false))
        {
            Query query = new TermQuery(new Term("test", "foo"));
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new QueryScorer(query));
            AssertEquals("this is a <B>foo</B> bar example", highlighter.GetBestFragment(analyzer, "test", "this is a foo bar example"));
            AssertNull(highlighter.GetBestFragment(analyzer, "test", "this does not match"));
        }
    }

    public virtual void TestBooleanQuery()
    {
        using (Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false))
        {
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            query.Add(new TermQuery(new Term("test", "foo")), Occur.Must);
            query.Add(new TermQuery(new Term("test", "bar")), Occur.Must);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new QueryScorer(query.Build()));
            AssertEquals("this is a <B>foo</B> <B>bar</B> example", highlighter.GetBestFragment(analyzer, "test", "this is a foo bar example"));
            AssertNull(highlighter.GetBestFragment(analyzer, "test", "this does not match"));
        }
    }

    public virtual void TestPhraseQuery()
    {
        using (Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false))
        {
            PhraseQuery query = new PhraseQuery("test", "foo", "bar");
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new QueryScorer(query));
            AssertEquals("this is a <B>foo</B> <B>bar</B> example", highlighter.GetBestFragment(analyzer, "test", "this is a foo bar example"));
            AssertNull(highlighter.GetBestFragment(analyzer, "test", "this does not match"));
        }
    }

    public virtual void TestSpanNearQuery()
    {
        using (Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false))
        {
            Query query = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("test", "foo")), new SpanTermQuery(new Term("test", "bar")) }, 0, true);
            Highlighter highlighter = new Highlighter(new SimpleHTMLFormatter(), new QueryScorer(query));
            AssertEquals("this is a <B>foo</B> <B>bar</B> example", highlighter.GetBestFragment(analyzer, "test", "this is a foo bar example"));
            AssertNull(highlighter.GetBestFragment(analyzer, "test", "this does not match"));
        }
    }
}
