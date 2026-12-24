using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Util;
using Lucene.Util;
using Snowball;

namespace Lucene.Analysis.Ga;

/// <summary>
/// <see cref="Lucene.Analysis.Analyzer"/> for Irish.
/// </summary>
/// <remarks>Since: 3.6.0</remarks>
public sealed class IrishAnalyzer : StopwordAnalyzerBase
{
    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// File containing default Irish stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "irish_stop.txt";
    private static readonly CharArraySet DEFAULT_ARTICLES = CharArraySet.UnmodifiableSet(new CharArraySet(Arrays.AsList("d", "m", "b"), true));
    /// <summary>
    /// When StandardTokenizer splits t‑athair into {t, athair}, we don't want to cause a position
    /// increment, otherwise there will be problems with phrase queries versus tAthair (which would not
    /// have a gap).
    /// </summary>
    private static readonly CharArraySet HYPHENATIONS = CharArraySet.UnmodifiableSet(new CharArraySet(Arrays.AsList("h", "n", "t"), true));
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
    /// static final set the first time.;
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
            catch (IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new IOException("Unable to load default stopword set", ex);
            }
        }
    }

    /// <summary>
    /// Builds an analyzer with the default stop words: <see cref="DEFAULT_STOPWORD_FILE"/>.
    /// </summary>
    public IrishAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public IrishAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before stemming.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public IrishAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> which tokenizes all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns>A <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from an
    ///     <see cref="StandardTokenizer"/> filtered with <see cref="IrishLowerCaseFilter"/>, <c>StopFilter</c>,
    ///     <see cref="SetKeywordMarkerFilter"/> if a stem exclusion set is provided and <see cref="SnowballFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new StopFilter(source, HYPHENATIONS);
        result = new ElisionFilter(result, DEFAULT_ARTICLES);
        result = new IrishLowerCaseFilter(result);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        result = new SnowballFilter(result, new IrishStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new ElisionFilter(@in, DEFAULT_ARTICLES);
        result = new IrishLowerCaseFilter(result);
        return result;
    }
}
