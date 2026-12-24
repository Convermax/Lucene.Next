using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Fr;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for French language.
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
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class FrenchAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default French stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "french_stop.txt";
    /// <summary>
    /// Default set of articles for ElisionFilter
    /// </summary>
    public static readonly CharArraySet DEFAULT_ARTICLES = CharArraySet.UnmodifiableSet(new CharArraySet(Arrays.AsList("l", "m", "t", "qu", "n", "s", "j", "d", "c", "jusqu", "quoiqu", "lorsqu", "puisqu"), true));
    /// <summary>
    /// Contains words that should be indexed but not stemmed.
    /// </summary>
    private readonly CharArraySet excltable;
    /// <summary>
    /// Returns an unmodifiable instance of the default stop-words set.
    /// </summary>
    /// <returns>an unmodifiable instance of the default stop-words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DEFAULT_STOP_SET;
    }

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
    /// Builds an analyzer with the default stop words (<see cref="GetDefaultStopSet"/>).
    /// </summary>
    public FrenchAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public FrenchAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclutionSet">a stemming exclusion set</param>
    public FrenchAnalyzer(CharArraySet stopwords, CharArraySet stemExclutionSet) : base(stopwords)
    {
        this.excltable = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclutionSet));
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <see cref="ElisionFilter"/>, <c>LowerCaseFilter</c>, <c>StopFilter</c>, <see cref="SetKeywordMarkerFilter"/> if a stem exclusion set is provided, and <see cref="FrenchLightStemFilter"/></returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new ElisionFilter(source, DEFAULT_ARTICLES);
        result = new LowerCaseFilter(result);
        result = new StopFilter(result, stopwords);
        if (!excltable.IsEmpty())
            result = new SetKeywordMarkerFilter(result, excltable);
        result = new FrenchLightStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new ElisionFilter(@in, DEFAULT_ARTICLES);
        result = new LowerCaseFilter(result);
        return result;
    }
}
