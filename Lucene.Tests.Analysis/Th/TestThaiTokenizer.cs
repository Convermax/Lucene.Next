using Lucene.Analysis;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Th;

/// <summary>
/// Test case for <see cref="ThaiTokenizer"/>.
/// </summary>
public class TestThaiTokenizer : BaseTokenStreamTestCase
{
    public override void SetUp()
    {
        base.SetUp();
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
    }

    public virtual void TestDefaultSegmentation()
    {
        Tokenizer tokenizer = new ThaiTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("ภาษาไทย"));
        AssertTokenStreamContents(tokenizer, new string[] { "ภาษา", "ไทย" });
    }

    public virtual void TestUserDictionary()
    {
        CharArraySet userDict = new CharArraySet(new[] { "พารากอน", "คนขับรถ" }, false);
        Tokenizer tokenizer = new ThaiTokenizer(userDict);
        tokenizer.SetReader(new System.IO.StringReader("ไปพารากอนกัน"));
        AssertTokenStreamContents(tokenizer, new string[] { "ไป", "พารากอน", "กัน" });
    }

    // empty string in a segmentation dictionary REALLY does not make sense...
    // but don't crash on it
    public virtual void TestUserDictionaryEmptyString()
    {
        CharArraySet userDict = new CharArraySet(new[] { "", "พารากอน" }, false);
        Tokenizer tokenizer = new ThaiTokenizer(userDict);
        tokenizer.SetReader(new System.IO.StringReader("ไปพารากอนกัน"));
        AssertTokenStreamContents(tokenizer, new string[] { "ไป", "พารากอน", "กัน" });
    }

    public virtual void TestMultipleUserDictionaryTermsAndOffsets()
    {
        CharArraySet userDict = new CharArraySet(new[] { "พารากอน", "คนขับรถ" }, false);
        Tokenizer tokenizer = new ThaiTokenizer(userDict);
        tokenizer.SetReader(new System.IO.StringReader("เขาเป็นคนขับรถไปพารากอน"));
        AssertTokenStreamContents(tokenizer, new string[] { "เขา", "เป็น", "คนขับรถ", "ไป", "พารากอน" }, new int[] { 0, 3, 7, 14, 16 }, new int[] { 3, 7, 14, 16, 23 });
    }

    public virtual void TestEmptyUserDictionary()
    {
        CharArraySet userDict = new CharArraySet(0, false);
        Tokenizer tokenizer = new ThaiTokenizer(userDict);
        tokenizer.SetReader(new System.IO.StringReader("ภาษาไทย"));
        AssertTokenStreamContents(tokenizer, new string[] { "ภาษา", "ไทย" });
    }

    public virtual void TestLongTextAcrossBufferBoundary()
    {
        // Generate long Thai text (> 1024 chars) with spaces as clause boundaries
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < 110; i++)
        {
            sb.Append("ภาษาไทย "); // 9 chars per repetition, 110 * 9 = 990 chars
        }
        // Now at ~990 chars; add words spanning across index 1024
        sb.Append("มหาวิทยาลัย "); // 12 chars -> total ~1002
        sb.Append("กรุงเทพมหานคร "); // 14 chars -> total ~1016
        sb.Append("ประเทศไทย"); // 9 chars -> total ~1025, crossing 1024 boundary

        Tokenizer tokenizer = new ThaiTokenizer();
        tokenizer.SetReader(new System.IO.StringReader(sb.ToString()));
        tokenizer.Reset();
        bool foundCrossingWord = false;
        Lucene.Analysis.Tokenattributes.CharTermAttribute termAtt = tokenizer.AddAttribute<Lucene.Analysis.Tokenattributes.CharTermAttribute>(typeof(Lucene.Analysis.Tokenattributes.CharTermAttribute));
        while (tokenizer.IncrementToken())
        {
            string term = termAtt.ToString();
            if ("ประเทศ".Equals(term))
            {
                foundCrossingWord = true;
            }
            AssertFalse("Word should not be truncated into fragment 'ประ'", "ประ".Equals(term));
            AssertFalse("Word should not be truncated into fragment 'เทศ'", "เทศ".Equals(term));
        }
        tokenizer.End();
        tokenizer.Dispose();
        AssertTrue("Should find intact term 'ประเทศ'", foundCrossingWord);
    }

    public virtual void TestCustomBufferSize()
    {
        // Tiny buffer size of 32 chars
        Tokenizer tokenizer = new ThaiTokenizer(32);
        tokenizer.SetReader(new System.IO.StringReader("การทดสอบ ภาษาไทย มหาวิทยาลัย"));
        AssertTokenStreamContents(tokenizer, new string[] { "การ", "ทดสอบ", "ภาษา", "ไทย", "มหาวิทยาลัย" });
    }

    public virtual void TestFactoryWithBufferSize()
    {
        Dictionary<string, string> args = new Dictionary<string, string> { ["bufferSize"] = "2048" };
        ThaiTokenizerFactory factory = new ThaiTokenizerFactory(args);
        Tokenizer tokenizer = factory.Create();
        tokenizer.SetReader(new System.IO.StringReader("ภาษาไทย"));
        AssertTokenStreamContents(tokenizer, new string[] { "ภาษา", "ไทย" });
    }
}
