using J2N;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Analysis.Hunspell;

public abstract class StemmerTestBase : LuceneTestCase
{
    private static Stemmer stemmer;
    public override void Dispose()
    {
        base.Dispose();
        stemmer = null;
    }

    internal void Init(string affix, string dictionary)
    {
        Init(false, affix, dictionary);
    }

    internal void Init(bool ignoreCase, string affix, params string[] dictionaries)
    {
        stemmer = new Stemmer(LoadDictionary(ignoreCase, affix, dictionaries));
    }

    internal Dictionary LoadDictionary(bool ignoreCase, string affix, params string[] dictionaries)
    {
        if (dictionaries.Length == 0)
        {
            throw new ArgumentException("there must be at least one dictionary");
        }

        var ns = GetType().Namespace.Replace("Lucene.", "Lucene.Tests.") + ".";

        System.IO.Stream affixStream = typeof(StemmerTestBase).GetResourceAsStream(ns + affix);
        if (affixStream == null)
        {
            throw new FileNotFoundException("file not found: " + affix);
        }

        System.IO.Stream[] dictStreams = new System.IO.Stream[dictionaries.Length];
        for (int i = 0; i < dictionaries.Length; i++)
        {
            dictStreams[i] = typeof(StemmerTestBase).GetResourceAsStream(ns + dictionaries[i]);
            if (dictStreams[i] == null)
            {
                throw new FileNotFoundException("file not found: " + dictStreams[i]);
            }
        }

        return LoadDictionary(ignoreCase, affixStream, dictStreams);
    }

    public Dictionary LoadDictionary(bool ignoreCase, System.IO.Stream affixStream, params System.IO.Stream[] dictStreams)
    {
        try
        {
            ByteBuffersDirectory dir = new ByteBuffersDirectory();
            return new Dictionary(dir, "dictionary", affixStream, DummyArrays.AsList(dictStreams), ignoreCase);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(affixStream);
            IOUtils.CloseWhileHandlingException(dictStreams);
        }
    }

    internal static void AssertStemsTo(string s, params string[] expected)
    {
        AssertNotNull(stemmer);
        DummyArrays.Sort(expected);
        IList<CharsRef> stems = stemmer.Stem(s);
        string[] actual = new string[stems.Count];
        for (int i = 0; i < actual.Length; i++)
        {
            actual[i] = stems[i].ToString();
        }

        DummyArrays.Sort(actual);
        AssertArrayEquals("expected=" + DummyArrays.ToString(expected) + ",actual=" + DummyArrays.ToString(actual), expected, actual);
    }
}
