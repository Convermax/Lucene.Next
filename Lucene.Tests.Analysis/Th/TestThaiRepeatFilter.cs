using Lucene.Analysis;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Th;

/// <summary>
/// Test case for <see cref="ThaiRepeatFilter"/>.
/// </summary>
public class TestThaiRepeatFilter : BaseTokenStreamTestCase
{
    public virtual void TestStandaloneMaiyamok()
    {
        // Standalone token "ๆ" after "เร็ว"
        TokenStream ts = WhitespaceMockTokenizer("เร็ว ๆ");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "เร็ว", "เร็ว" }, new int[] { 0, 5 }, new int[] { 4, 6 });
    }

    public virtual void TestAttachedMaiyamok()
    {
        // Attached "ๆ" at the end of word "เร็วๆ"
        TokenStream ts = WhitespaceMockTokenizer("เร็วๆ");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "เร็ว", "เร็ว" }, new int[] { 0, 4 }, new int[] { 4, 5 });
    }

    public virtual void TestMultipleMaiyamok()
    {
        // Double Maiyamok "มากๆๆ"
        TokenStream ts = WhitespaceMockTokenizer("มากๆๆ");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "มาก", "มาก", "มาก" }, new int[] { 0, 3, 4 }, new int[] { 3, 4, 5 });

        // Separate tokens "มาก ๆ ๆ"
        ts = WhitespaceMockTokenizer("มาก ๆ ๆ");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "มาก", "มาก", "มาก" }, new int[] { 0, 4, 6 }, new int[] { 3, 5, 7 });
    }

    public virtual void TestInSentence()
    {
        TokenStream ts = WhitespaceMockTokenizer("เด็ก ๆ กำลัง วิ่ง เล่น");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "เด็ก", "เด็ก", "กำลัง", "วิ่ง", "เล่น" }, new int[] { 0, 5, 7, 13, 18 }, new int[] { 4, 6, 12, 17, 22 });
    }

    public virtual void TestLeadingDanglingMaiyamok()
    {
        // Maiyamok at stream start with no preceding token
        TokenStream ts = WhitespaceMockTokenizer("ๆ ครับ");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { "ครับ" });
    }

    public virtual void TestEmpty()
    {
        TokenStream ts = WhitespaceMockTokenizer("");
        ts = new ThaiRepeatFilter(ts);
        AssertTokenStreamContents(ts, new string[] { });
    }

    public virtual void TestWithThaiTokenizer()
    {
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
        Tokenizer tokenizer = new ThaiTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("วิ่งเร็วๆ"));
        TokenStream ts = new ThaiRepeatFilter(tokenizer);
        AssertTokenStreamContents(ts, new string[] { "วิ่ง", "เร็ว", "เร็ว" }, new int[] { 0, 4, 8 }, new int[] { 4, 8, 9 });
    }

    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new ThaiRepeatFilter(tokenizer));
        }
    }
}
