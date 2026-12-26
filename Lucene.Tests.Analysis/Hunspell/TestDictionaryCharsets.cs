using System.Text;
using Lucene.Analysis.Compound.Hyphenation;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// Our own: dictionaries in the character sets that hunspell knows. Java finds all of them but one by itself, .NET hardly any, and the test dictionaries
/// of Java are all in UTF-8 or Latin-1. The bytes are those that Java writes.
/// </summary>
public class TestDictionaryCharsets : LuceneTestCase
{
    [Theory]
    [InlineData("UTF-8", "слово", "D181D0BBD0BED0B2D0BE")]
    [InlineData("ISO8859-1", "élève", "E96CE87665")]
    [InlineData("ISO8859-2", "żółw", "BFF3B377")]
    [InlineData("ISO8859-5", "слово", "E1DBDED2DE")]
    [InlineData("ISO8859-7", "λέξη", "EBDDEEE7")]
    [InlineData("ISO8859-9", "kılıç", "6BFD6CFDE7")]
    [InlineData("ISO8859-13", "žodis", "FE6F646973")]
    [InlineData("ISO8859-14", "tŷ", "74FE")]
    [InlineData("ISO8859-15", "œuvre", "BD75767265")]
    [InlineData("KOI8-R", "слово", "D3CCCFD7CF")]
    [InlineData("KOI8-U", "їжак", "A7D6C1CB")]
    [InlineData("cp1251", "слово", "F1EBEEE2EE")]
    [InlineData("microsoft-cp1251", "слово", "F1EBEEE2EE")]
    [InlineData("TIS620-2533", "คำ", "A4D3")]
    public virtual void TestWordAndSuffix(string charset, string word, string bytes)
    {
        byte[] written = Convert.FromHexString(bytes);
        // the word itself is a suffix too, so that the affixes are read in this character set as well
        byte[] affixes = [.. Encoding.ASCII.GetBytes("SET " + charset + "\nSFX A Y 1\nSFX A 0 "), .. written, .. Encoding.ASCII.GetBytes(" .\n")];
        byte[] words = [.. Encoding.ASCII.GetBytes("1\n"), .. written, .. Encoding.ASCII.GetBytes("/A\n")];
        Hunspell hunspell = new Hunspell(new Dictionary(new ByteBuffersDirectory(), "", new MemoryStream(affixes), new MemoryStream(words)));
        AssertTrue(hunspell.Spell(word));
        AssertTrue(hunspell.Spell(word + word));
        AssertFalse(hunspell.Spell(word + word + word));
        AssertArrayEquals(new[] { word }, hunspell.GetRoots(word + word).ToArray());
    }

    /// <summary>
    /// Patterns for hyphenation say in their first line in which character set they are, and Java's XML parser listens to it.
    /// </summary>
    public virtual void TestHyphenationPatterns()
    {
        byte[] file = [.. Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"ISO-8859-2\"?>\n<hyphenation-info><hyphen-min before=\"1\" after=\"1\"/><classes>aA "),
            0xB3, 0xA3, .. Encoding.ASCII.GetBytes(" "), 0xBF, 0xAF, .. Encoding.ASCII.GetBytes("</classes><patterns>"), 0xB3, .. Encoding.ASCII.GetBytes("1"), 0xBF, .. Encoding.ASCII.GetBytes("</patterns></hyphenation-info>")];
        HyphenationTree tree = new HyphenationTree();
        tree.LoadPatterns(new InputSource(new MemoryStream(file)));
        AssertArrayEquals(new[] { 0, 2, 4 }, tree.Hyphenate("aŁŻa", 1, 1).HyphenationPoints);
    }
}
