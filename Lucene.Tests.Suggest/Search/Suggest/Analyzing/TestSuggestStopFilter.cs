using Lucene.Analysis;
using Lucene.Tests.Analysis;

namespace Lucene.Search.Suggest.Analyzing;

public class TestSuggestStopFilter : BaseTokenStreamTestCase
{
    public virtual void TestEndNotStopWord()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("to");
        Tokenizer stream = new MockTokenizer();
        stream.SetReader(new StringReader("go to"));
        TokenStream filter = new SuggestStopFilter(stream, stopWords);
        AssertTokenStreamContents(filter, new string[] { "go", "to" }, new int[] { 0, 3 }, new int[] { 2, 5 }, null, new int[] { 1, 1 }, null, 5, new bool[] { false, true }, true);
    }

    public virtual void TestEndIsStopWord()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("to");
        Tokenizer stream = new MockTokenizer();
        stream.SetReader(new StringReader("go to "));
        TokenStream filter = new SuggestStopFilter(stream, stopWords);
        AssertTokenStreamContents(filter, new string[] { "go" }, new int[] { 0 }, new int[] { 2 }, null, new int[] { 1 }, null, 6, new bool[] { false }, true);
    }

    public virtual void TestMidStopWord()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("to");
        Tokenizer stream = new MockTokenizer();
        stream.SetReader(new StringReader("go to school"));
        TokenStream filter = new SuggestStopFilter(stream, stopWords);
        AssertTokenStreamContents(filter, new string[] { "go", "school" }, new int[] { 0, 6 }, new int[] { 2, 12 }, null, new int[] { 1, 2 }, null, 12, new bool[] { false, false }, true);
    }

    public virtual void TestMultipleStopWords()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("to", "the", "a");
        Tokenizer stream = new MockTokenizer();
        stream.SetReader(new StringReader("go to a the school"));
        TokenStream filter = new SuggestStopFilter(stream, stopWords);
        AssertTokenStreamContents(filter, new string[] { "go", "school" }, new int[] { 0, 12 }, new int[] { 2, 18 }, null, new int[] { 1, 4 }, null, 18, new bool[] { false, false }, true);
    }

    public virtual void TestMultipleStopWordsEnd()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("to", "the", "a");
        Tokenizer stream = new MockTokenizer();
        stream.SetReader(new StringReader("go to a the"));
        TokenStream filter = new SuggestStopFilter(stream, stopWords);
        AssertTokenStreamContents(filter, new string[] { "go", "the" }, new int[] { 0, 8 }, new int[] { 2, 11 }, null, new int[] { 1, 3 }, null, 11, new bool[] { false, true }, true);
    }

    public virtual void TestMultipleStopWordsEnd2()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("to", "the", "a");
        Tokenizer stream = new MockTokenizer();
        stream.SetReader(new StringReader("go to a the "));
        TokenStream filter = new SuggestStopFilter(stream, stopWords);
        AssertTokenStreamContents(filter, new string[] { "go" }, new int[] { 0 }, new int[] { 2 }, null, new int[] { 1 }, null, 12, new bool[] { false }, true);
    }
}
