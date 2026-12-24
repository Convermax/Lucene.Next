using J2N;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Cz;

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
            catch (System.IO.IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new System.IO.IOException("Unable to load default stopword set", ex);
            }
        }
    }

    private readonly CharArraySet stemExclusionTable;
    /// <summary>
    /// Builds an analyzer with the default stop words ({@link #getDefaultStopSet()}).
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
    /// Builds an analyzer with the given stop words and a set of work to be excluded from the {@link
    /// CzechStemFilter}.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionTable">a stemming exclusion set</param>
    public CzechAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionTable) : base(stopwords)
    {
        this.stemExclusionTable = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionTable));
    }

    /// <summary>
    /// Creates {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} used to tokenize all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>{@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from a {@link
    ///     StandardTokenizer} filtered with {@link LowerCaseFilter}, {@link StopFilter}, and {@link
    ///     CzechStemFilter} (only if version is &gt;= LUCENE_31). If a stem exclusion set is provided
    ///     via {@link #CzechAnalyzer(CharArraySet, CharArraySet)} a {@link SetKeywordMarkerFilter} is
    ///     added before {@link CzechStemFilter}.</returns>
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
