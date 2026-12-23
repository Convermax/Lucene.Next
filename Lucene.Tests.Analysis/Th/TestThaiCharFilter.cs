using Lucene.Analysis;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Th;

/// <summary>
/// Test case for <see cref="ThaiCharFilter"/>.
/// </summary>
public class TestThaiCharFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// Double Sara E (เ + เ) normalized to Sara Ae (แ) with offset correction
    /// </summary>
    public virtual void TestDoubleSaraE()
    {
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader("เเมว"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "แมว" }, new int[] { 0 }, new int[] { 4 }, 4);
    }

    /// <summary>
    /// Sara Am recomposition (ํ + า -> ำ, and ํ + tone + า -> tone + ำ)
    /// </summary>
    public virtual void TestSaraAmRecomposition()
    {
        // น + ํ + ้ + า (4 chars) -> น้ำ (3 chars)
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader("น\u0E4D\u0E49\u0E32"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "น้ำ" }, new int[] { 0 }, new int[] { 4 }, 4);

        // ท + ํ + า (3 chars) -> ทำ (2 chars)
        reader = new ThaiCharFilter(new System.IO.StringReader("ท\u0E4D\u0E32"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ทำ" }, new int[] { 0 }, new int[] { 3 }, 3);
    }

    /// <summary>
    /// Consecutive repeated diacritics / tone marks deduplication
    /// </summary>
    public virtual void TestDuplicateDiacritics()
    {
        // ด + ี + ี (3 chars) -> ดี (2 chars)
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader("ดีี"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ดี" }, new int[] { 0 }, new int[] { 3 }, 3);

        // ไ + ม + ้ + ้ (4 chars) -> ไม้ (3 chars)
        reader = new ThaiCharFilter(new System.IO.StringReader("ไม้้"));
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ไม้" }, new int[] { 0 }, new int[] { 4 }, 4);
    }

    /// <summary>
    /// Zero-width space and joiner removal
    /// </summary>
    public virtual void TestZeroWidth()
    {
        // สวัส + \u200B + ดี (7 chars in input) -> สวัสดี (6 chars in output, endOffset 7)
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader("สวัส\u200Bดี"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "สวัสดี" }, new int[] { 0 }, new int[] { 7 }, 7);
    }

    /// <summary>
    /// Misplaced tone mark before above/below vowel swapped to canonical order
    /// </summary>
    public virtual void TestToneReordering()
    {
        // บ + ่ + ั + น -> บ + ั + ่ + น (บั่น)
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader("บ\u0E48\u0E31น"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "บั่น" }, new int[] { 0 }, new int[] { 4 }, 4);
    }

    /// <summary>
    /// Lakkhangyao (ๅ) converted to Sara Aa (า) except after Ru (ฤ) or Lu (ฦ)
    /// </summary>
    public virtual void TestLakkhangyao()
    {
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader("ฤๅ ฦๅ กๅ"));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "ฤๅ", "ฦๅ", "กา" }, new int[] { 0, 3, 6 }, new int[] { 2, 5, 8 }, 8);
    }

    /// <summary>
    /// Demonstrates that pre-tokenization char filtering allows BreakIterator to segment words
    /// correctly that would otherwise be mistakenly merged into one huge token.
    /// </summary>
    public virtual void TestBreakIteratorSegmentationWithCharFilter()
    {
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
        System.IO.TextReader reader = new ThaiCharFilter(new System.IO.StringReader("ฉันรักเเมวมาก"));
        Tokenizer tokenizer = new ThaiTokenizer();
        tokenizer.SetReader(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "ฉัน", "รัก", "แมว", "มาก" }, new int[] { 0, 3, 6, 10 }, new int[] { 3, 6, 10, 13 }, 13);
    }

    public virtual void TestEmpty()
    {
        CharFilter reader = new ThaiCharFilter(new System.IO.StringReader(""));
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { });
    }

    public virtual void TestRandom()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        public override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new ThaiCharFilter(reader);
        }
    }
}
