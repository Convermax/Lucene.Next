using System.Text;
using J2N.Text;
using Lucene.Tests.Util;

namespace Lucene.Analysis;

public class TestWordlistLoader : LuceneTestCase
{
    public virtual void TestWordlistLoading()
    {
        string s = "ONE\n  two \nthree\n\n";
        CharArraySet wordSet1 = WordlistLoader.GetWordSet(new System.IO.StringReader(s));
        CheckSet(wordSet1);
        CharArraySet wordSet2 = WordlistLoader.GetWordSet(new System.IO.MemoryStream(Encoding.UTF8.GetBytes(s)));
        CheckSet(wordSet2);
    }

    public virtual void TestComments()
    {
        string s = "ONE\n  two \nthree\n#comment";
        CharArraySet wordSet1 = WordlistLoader.GetWordSet(new System.IO.StringReader(s), "#");
        CheckSet(wordSet1);
        AssertFalse(wordSet1.Contains("#comment"));
        AssertFalse(wordSet1.Contains("comment"));
    }

    private void CheckSet(CharArraySet wordset)
    {
        AssertEquals(3, wordset.Count);
        // case is not modified
        AssertTrue(wordset.Contains("ONE"));
        // surrounding whitespace is removed
        AssertTrue(wordset.Contains("two"));
        AssertTrue(wordset.Contains("three"));
        AssertFalse(wordset.Contains("four"));
    }

    /// <summary>
    /// Test stopwords in snowball format
    /// </summary>
    public virtual void TestSnowballListLoading()
    {
        string s = "|comment\n" + " |comment\n" + "\n" + "  \t\n" + " |comment | comment\n" + "ONE\n" + "   two   \n" + " three   four five \n" + "six seven | comment\n";
        // multiple stopwords + comment
        CharArraySet wordset = WordlistLoader.GetSnowballWordSet(new System.IO.StringReader(s));
        AssertEquals(7, wordset.Count);
        AssertTrue(wordset.Contains("ONE"));
        AssertTrue(wordset.Contains("two"));
        AssertTrue(wordset.Contains("three"));
        AssertTrue(wordset.Contains("four"));
        AssertTrue(wordset.Contains("five"));
        AssertTrue(wordset.Contains("six"));
        AssertTrue(wordset.Contains("seven"));
    }

    public virtual void TestGetLines()
    {
        string s = "One \n#Comment \n \n Two \n  Three  \n";
        Encoding charset = Encoding.UTF8;
        byte[] sByteArr = s.GetBytes(charset);
        System.IO.Stream sInputStream = new System.IO.MemoryStream(sByteArr);
        IList<string> lines = WordlistLoader.GetLines(sInputStream, charset);
        AssertEquals(3, lines.Count);
        AssertEquals("One", lines[0]);
        AssertEquals("Two", lines[1]);
        AssertEquals("Three", lines[2]);
    }
}
