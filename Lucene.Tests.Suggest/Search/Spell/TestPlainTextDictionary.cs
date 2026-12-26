using Lucene.Tests.Util;

namespace Lucene.Search.Spell;

/// <summary>
/// Test case for PlainTextDictionary
/// </summary>
public class TestPlainTextDictionary : LuceneTestCase
{
    public virtual void TestBuild()
    {
        string LF = Environment.NewLine;
        string input = "oneword" + LF + "twoword" + LF + "threeword";
        PlainTextDictionary ptd = new PlainTextDictionary(new StringReader(input));
        Directory ramDir = NewDirectory();
        SpellChecker spellChecker = new SpellChecker(ramDir);
        spellChecker.IndexDictionary(ptd, NewIndexWriterConfig(), false);
        string[] similar = spellChecker.SuggestSimilar("", 2);
        AssertEquals(0, similar.Length);
        similar = spellChecker.SuggestSimilar("treeword", 2);
        AssertEquals(2, similar.Length);
        AssertEquals(similar[0], "threeword");
        AssertEquals(similar[1], "oneword");
        spellChecker.Dispose();
        ramDir.Dispose();
    }
}
