using J2N;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;

namespace Lucene.Analysis.En;

public sealed class EnglishAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// An unmodifiable set containing some common English words that are not usually useful for
    /// searching.
    /// </summary>
    public static readonly CharArraySet ENGLISH_STOP_WORDS_SET;
    static EnglishAnalyzer()
    {
        List<string> stopWords = DummyArrays.AsList("a", "an", "and", "are", "as", "at", "be", "but", "by", "for", "if", "in", "into", "is", "it", "no", "not", "of", "on", "or", "such", "that", "the", "their", "then", "there", "these", "they", "this", "to", "was", "will", "with");
        CharArraySet stopSet = new CharArraySet(stopWords, false);
        ENGLISH_STOP_WORDS_SET = CharArraySet.UnmodifiableSet(stopSet);
    }

    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// Returns an unmodifiable instance of the default stop words set.
    /// </summary>
    /// <returns>default stop words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return ENGLISH_STOP_WORDS_SET;
    }

    /// <summary>
    /// Builds an analyzer with the default stop words: {@link #getDefaultStopSet}.
    /// </summary>
    public EnglishAnalyzer() : this(ENGLISH_STOP_WORDS_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public EnglishAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words. If a non-empty stem exclusion set is provided
    /// this analyzer will add a {@link SetKeywordMarkerFilter} before stemming.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionSet">a set of terms not to be stemmed</param>
    public EnglishAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates a {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} which tokenizes all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>A {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from an
    ///     {@link StandardTokenizer} filtered with {@link EnglishPossessiveFilter}, {@link
    ///     LowerCaseFilter}, {@link StopFilter}, {@link SetKeywordMarkerFilter} if a stem exclusion
    ///     set is provided and {@link PorterStemFilter}.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new EnglishPossessiveFilter(source);
        result = new LowerCaseFilter(result);
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        result = new PorterStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
