using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.De;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for German language.
/// </para>
/// <para>
/// Supports an external list of stopwords (words that will not be indexed at all) and an external
/// list of exclusions (word that will not be stemmed, but indexed). A default set of stopwords is
/// used unless an alternative list is specified, but the exclusion list is empty by default.
/// </para>
/// <para>
/// <b>NOTE</b>: This class uses the same <c>Lucene.Util.Version</c> dependent
/// settings as <see cref="StandardAnalyzer"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: This class does not decompound nouns, additional data files are needed,
/// incompatible with the Apache 2.0 License. You can find these data files and example code for
/// decompounding <see href="https://github.com/uschindler/german-decompounder#lucene-api-example">here</see>.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>See <c>&lt;a</c> (href="https://github.com/uschindler/german-decompounder"&gt;https://github.com/uschindler/german-decompounder&lt;/a&gt;)</para>
/// </remarks>
public sealed class GermanAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default German stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "german_stop.txt";
    /// <summary>
    /// Returns a set of default German-stopwords
    /// </summary>
    /// <returns>a set of default German-stopwords</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_SET;
    }

    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_SET;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_SET = WordlistLoader.GetSnowballWordSet(IOUtils.RequireResourceNonNull(typeof(SnowballFilter).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE));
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
    /// Contains words that should be indexed but not stemmed.
    /// </summary>
    private readonly CharArraySet exclusionSet;
    /// <summary>
    /// Builds an analyzer with the default stop words: <see cref="GetDefaultStopSet()"/>.
    /// </summary>
    public GermanAnalyzer() : this(DefaultSetHolder.DEFAULT_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public GermanAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionSet">a stemming exclusion set</param>
    public GermanAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        exclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <c>LowerCaseFilter</c>, <c>StopFilter</c>, <see cref="SetKeywordMarkerFilter"/> if a stem exclusion set is provided, <see cref="GermanNormalizationFilter"/> and <see cref="GermanLightStemFilter"/></returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        result = new SetKeywordMarkerFilter(result, exclusionSet);
        result = new GermanNormalizationFilter(result);
        result = new GermanLightStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new GermanNormalizationFilter(result);
        return result;
    }
}
