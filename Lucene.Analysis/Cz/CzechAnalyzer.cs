using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Cz;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for Czech language.
/// </para>
/// <para>
/// Supports an external list of stopwords (words that will not be indexed at all). A default set
/// of stopwords is used unless an alternative list is specified.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class CzechAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Czech stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Cz.stopwords.txt";
    /// <summary>
    /// Returns a set of default Czech-stopwords
    /// </summary>
    /// <returns>a set of default Czech-stopwords</returns>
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
                DEFAULT_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(CzechAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), "#");
            }
            catch (IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new IOException("Unable to load default stopword set", ex);
            }
        }
    }

    private readonly CharArraySet stemExclusionTable;
    /// <summary>
    /// Builds an analyzer with the default stop words (<see cref="GetDefaultStopSet()"/>).
    /// </summary>
    public CzechAnalyzer() : this(DefaultSetHolder.DEFAULT_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public CzechAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words and a set of work to be excluded from the <see cref="CzechStemFilter"/>.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionTable">a stemming exclusion set</param>
    public CzechAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionTable) : base(stopwords)
    {
        this.stemExclusionTable = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionTable));
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <c>LowerCaseFilter</c>, <c>StopFilter</c>, and <see cref="CzechStemFilter"/> (only if version is &gt;= LUCENE_31). If a stem exclusion set is provided
    ///     via <see cref="CzechAnalyzer(CharArraySet, CharArraySet)"/> a <see cref="SetKeywordMarkerFilter"/> is
    ///     added before <see cref="CzechStemFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        if (!this.stemExclusionTable.IsEmpty())
            result = new SetKeywordMarkerFilter(result, stemExclusionTable);
        result = new CzechStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
