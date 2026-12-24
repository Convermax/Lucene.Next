using J2N;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Util;

namespace Lucene.Analysis.Synonym;

public abstract class BaseSynonymParserTestCase : BaseTokenStreamTestCase
{
    /// <summary>
    /// Helper method to validate synonym parsing.
    /// </summary>
    /// <param name = "synonymMap">the generated synonym map after parsing</param>
    /// <param name = "word">word (phrase) we are validating the synonyms for. Should be the value that comes
    ///     out of the analyzer. All spaces will be replaced by word separators.</param>
    /// <param name = "includeOrig">if synonyms should include original</param>
    /// <param name = "synonyms">actual synonyms. All word separators are replaced with a single space.</param>
    public static void AssertEntryEquals(SynonymMap synonymMap, string word, bool includeOrig, string[] synonyms)
    {
        word = word.Replace(' ', SynonymMap.WORD_SEPARATOR);
        BytesRef value = Lucene.Util.Fst.Util.Get(synonymMap.fst, Lucene.Util.Fst.Util.ToUTF32(new CharsRef(word), new IntsRefBuilder()));
        AssertNotNull("No synonyms found for: " + word, value);
        ByteArrayDataInput bytesReader = new ByteArrayDataInput(value.bytes, value.offset, value.length);
        int code = bytesReader.ReadVInt();
        bool keepOrig = (code & 0x1) == 0;
        AssertEquals("Include original different than expected. Expected " + includeOrig + " was " + keepOrig, includeOrig, keepOrig);
        int count = code >>> 1;
        AssertEquals("Invalid synonym count. Expected " + synonyms.Length + " was " + count, synonyms.Length, count);
        HashSet<string> synonymSet = new HashSet<string>(DummyArrays.AsList(synonyms));
        BytesRef scratchBytes = new BytesRef();
        for (int i = 0; i < count; i++)
        {
            synonymMap.words.Get(bytesReader.ReadVInt(), scratchBytes);
            string synonym = scratchBytes.Utf8ToString().Replace(SynonymMap.WORD_SEPARATOR, ' ');
            AssertTrue("Unexpected synonym found: " + synonym, synonymSet.Contains(synonym));
        }
    }

    /// <summary>
    /// Validates that there are no synonyms for the given word.
    /// </summary>
    /// <param name = "synonymMap">the generated synonym map after parsing</param>
    /// <param name = "word">word (phrase) we are validating the synonyms for. Should be the value that comes
    ///     out of the analyzer. All spaces will be replaced by word separators.</param>
    public static void AssertEntryAbsent(SynonymMap synonymMap, string word)
    {
        word = word.Replace(' ', SynonymMap.WORD_SEPARATOR);
        BytesRef value = Lucene.Util.Fst.Util.Get(synonymMap.fst, Lucene.Util.Fst.Util.ToUTF32(new CharsRef(word), new IntsRefBuilder()));
        AssertNull("There should be no synonyms for: " + word, value);
    }

    public static void AssertEntryEquals(SynonymMap synonymMap, string word, bool includeOrig, string synonym)
    {
        AssertEntryEquals(synonymMap, word, includeOrig, new string[] { synonym });
    }

    public static void AssertAnalyzesToPositions(Analyzer a, string input, string[] output, string[] types, int[] posIncrements, int[] posLengths)
    {
        AssertAnalyzesTo(a, input, output, null, null, types, posIncrements, posLengths);
    }
}
