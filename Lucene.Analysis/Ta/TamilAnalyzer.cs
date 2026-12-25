using Lucene.Analysis.Core;
using Lucene.Analysis.In;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Snowball;
using Lucene.Analysis.Standard;
using Lucene.Util;
using Snowball;

namespace Lucene.Analysis.Ta;

/// <summary>
/// Analyzer for Tamil.
/// </summary>
/// <remarks>Since: 9.0</remarks>
public sealed class TamilAnalyzer : StopwordAnalyzerBase
{
    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// <para>
    /// File containing default Tamil stopwords.
    /// </para>
    /// <para>
    /// Default stopword list is from https://github.com/AshokR/TamilNLP (Apache 2 License)
    /// </para>
    /// </summary>
    public static readonly string DefaultStopwordFile = "Lucene.Analysis.Ta.stopwords.txt";
    private static readonly string StopwordsComment = "#";
    /// <summary>
    /// Returns an unmodifiable instance of the default stop-words set.
    /// </summary>
    /// <returns>an unmodifiable instance of the default stop-words set.</returns>
    public static CharArraySet GetDefaultStopSet()
    {
        return DefaultSetHolder.DefaultStopSet;
    }

    /// <summary>
    /// Atomically loads the DefaultStopSet in a lazy fashion once the outer class accesses the
    /// static final set the first time.;
    /// </summary>
    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DefaultStopSet;
        static DefaultSetHolder()
        {
            try
            {
                DefaultStopSet = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(TamilAnalyzer).GetResourceAsStream(DefaultStopwordFile), DefaultStopwordFile), StopwordsComment);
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
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    /// <param name = "stemExclusionSet">a stemming exclusion set</param>
    public TamilAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public TamilAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EmptySet)
    {
    }

    /// <summary>
    /// Builds an analyzer with the default stop words: <see cref="DefaultStopwordFile"/>.
    /// </summary>
    public TamilAnalyzer() : this(DefaultSetHolder.DefaultStopSet)
    {
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <see cref="LowerCaseFilter"/>, <see cref="DecimalDigitFilter"/>,
    ///     <see cref="IndicNormalizationFilter"/>, <see cref="SetKeywordMarkerFilter"/> if a stem exclusion set is
    ///     provided, <see cref="SnowballFilter"/>, and Tamil Stop words</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new DecimalDigitFilter(result);
        if (!stemExclusionSet.IsEmpty())
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        result = new IndicNormalizationFilter(result);
        result = new StopFilter(result, stopwords);
        result = new SnowballFilter(result, new TamilStemmer());
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new DecimalDigitFilter(result);
        result = new IndicNormalizationFilter(result);
        return result;
    }
}
