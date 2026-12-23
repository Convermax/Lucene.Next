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
}
