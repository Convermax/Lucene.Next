using J2N;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Th;

public class TestThaiTokenizerFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually decomposes text.
    /// </summary>
    public virtual void TestWordBreak()
    {
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
        Tokenizer tokenizer = TokenizerFactory("Thai").Create(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader("การที่ได้ต้องแสดงว่างานดี"));
        AssertTokenStreamContents(tokenizer, new string[] { "การ", "ที่", "ได้", "ต้อง", "แสดง", "ว่า", "งาน", "ดี" });
    }

    public virtual void TestCustomDictionary()
    {
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
        Tokenizer tokenizer = TokenizerFactory("Thai", "dictionary", "customThaiDictionary.txt").Create(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader("ไปพารากอน"));
        AssertTokenStreamContents(tokenizer, new string[] { "ไป", "พารากอน" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("Thai", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}
