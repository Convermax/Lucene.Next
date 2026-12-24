using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Sq;

/// <summary>
/// <para>
/// Tokenizes with <see cref="StandardTokenizer"/>, lower-cases, folds <c>ë</c>/<c>ç</c> and
/// in-word apostrophes with <see cref="AlbanianNormalizationFilter"/>, removes stop words and applies
/// </para>
/// </summary>
/// <summary>
/// <para>
/// list matches both <c>është</c> and <c>eshte</c>.
/// </para>
/// <para>
///
/// </para>
/// </summary>
public sealed class AlbanianAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Albanian stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "stopwords.txt";

    /// <summary>
    /// Returns an unmodifiable instance of the default stop-words set.
    /// </summary>
    /// <returns>an unmodifiable instance of the default stop-words set.</returns>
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
                // the stop filter runs after the normalizer, so the list (kept readable: që, aq, çdo) is
                // matched in its normalized spelling
                DEFAULT_STOP_SET = Normalized(
                    WordlistLoader.GetWordSet(
                        IOUtils.RequireResourceNonNull(
                            typeof(AlbanianAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE),
                            DEFAULT_STOPWORD_FILE),
                        "#"));
            }
            catch (IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new IOException("Unable to load default stopword set", ex);
            }
        }
    }

    private static CharArraySet Normalized(CharArraySet words)
    {
        AlbanianNormalizer normalizer = new AlbanianNormalizer();
        CharArraySet result = new CharArraySet(words.Size(), false);
        foreach (object word in words)
        {
            char[] chars = (char[])((char[])word).Clone();
            int len = normalizer.Normalize(chars, chars.Length);
            result.Add(new string(chars, 0, len));
        }
        return CharArraySet.UnmodifiableSet(result);
    }

    private readonly CharArraySet stemExclusionSet;

    /// <summary>
    /// Builds an analyzer with the default stop words: <see cref="DEFAULT_STOPWORD_FILE"/>.
    /// </summary>
    public AlbanianAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    public AlbanianAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before stemming.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public AlbanianAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> which tokenizes all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns>A <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from an
    ///     <see cref="StandardTokenizer"/> filtered with <c>LowerCaseFilter</c>, <see cref="AlbanianNormalizationFilter"/>, <c>StopFilter</c>, <see cref="SetKeywordMarkerFilter"/> if a stem
    ///     exclusion set is provided and <see cref="AlbanianLightStemFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new AlbanianNormalizationFilter(result);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
        {
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        }
        result = new AlbanianLightStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new AlbanianNormalizationFilter(result);
        return result;
    }
}
