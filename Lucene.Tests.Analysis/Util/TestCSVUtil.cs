using Lucene.Tests.Util;

namespace Lucene.Analysis.Util;

public class TestCSVUtil : LuceneTestCase
{
    public virtual void TestQuoteEscapeQuotes()
    {
        string input = "\"Let It Be\" is a song and album by the The Beatles.";
        string expectedOutput = input.Replace("\"", "\"\"");
        ImplTestQuoteEscape(input, expectedOutput);
    }

    public virtual void TestQuoteEscapeComma()
    {
        string input = "To be, or not to be ...";
        string expectedOutput = '"' + input + '"';
        ImplTestQuoteEscape(input, expectedOutput);
    }

    public virtual void TestQuoteEscapeQuotesAndComma()
    {
        string input = "\"To be, or not to be ...\" is a well-known phrase from Shakespeare's Hamlet.";
        string expectedOutput = '"' + input.Replace("\"", "\"\"") + '"';
        ImplTestQuoteEscape(input, expectedOutput);
    }

    private void ImplTestQuoteEscape(string input, string expectedOutput)
    {
        string actualOutput = CSVUtil.QuoteEscape(input);
        AssertEquals(expectedOutput, actualOutput);
    }
}
