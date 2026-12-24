using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Tr;
using Lucene.Util;
using Snowball;

namespace Lucene.Analysis.Az;

/// <summary>
/// <see cref="Analyzer"/> for Azerbaijani.
/// </summary>
public sealed class AzerbaijaniAnalyzer : StopwordAnalyzerBase
{
    private readonly CharArraySet stemExclusionSet;

    /// <summary>
    /// File containing default Azerbaijani stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "azerbaijani_stop.txt";

    /// <summary>
    /// Returns an unmodifiable instance of the default stop words set.
    /// </summary>
    /// <returns>default stop words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_STOP_SET;
    }

    /// <summary>
    /// Atomically loads the DEFAULT_STOP_SET in a lazy fashion once the outer class accesses the
    /// static final set the first time.
    /// </summary>
    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_STOP_SET;

        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_STOP_SET = WordlistLoader.GetSnowballWordSet(IOUtils.RequireResourceNonNull(typeof(SnowballFilter).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE));
            }
            catch (System.IO.IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new System.IO.IOException("Unable to load default stopword set", ex);
            }
        }
    }

    /// <summary>
    /// Builds an analyzer with the default stop words: <see cref="DEFAULT_STOPWORD_FILE"/>.
    /// </summary>
    public AzerbaijaniAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    public AzerbaijaniAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before stemming.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public AzerbaijaniAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a <see cref="Analyzer.TokenStreamComponents"/> which tokenizes all
    /// the text in the provided <see cref="System.IO.TextReader"/>.
    /// </summary>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new TurkishLowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
        {
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        }

        result = new SnowballFilter(result, new AzerbaijaniStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new TurkishLowerCaseFilter(@in);
    }
}
