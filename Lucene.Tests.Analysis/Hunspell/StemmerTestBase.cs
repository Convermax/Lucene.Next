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

        Stream affixStream = typeof(StemmerTestBase).GetResourceAsStream(ns + affix);
        if (affixStream == null)
        {
            throw new FileNotFoundException("file not found: " + affix);
        }

        Stream[] dictStreams = new Stream[dictionaries.Length];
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

    public Dictionary LoadDictionary(bool ignoreCase, Stream affixStream, params Stream[] dictStreams)
    {
        try
        {
            ByteBuffersDirectory dir = new ByteBuffersDirectory();
            return new Dictionary(dir, "dictionary", affixStream, Arrays.AsList(dictStreams), ignoreCase);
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
        Arrays.Sort(expected);
        IList<CharsRef> stems = stemmer.Stem(s);
        string[] actual = new string[stems.Count];
        for (int i = 0; i < actual.Length; i++)
        {
            actual[i] = stems[i].ToString();
        }

        Arrays.Sort(actual);
        AssertArrayEquals("expected=" + Arrays.ToString(expected) + ",actual=" + Arrays.ToString(actual), expected, actual);
    }
}
