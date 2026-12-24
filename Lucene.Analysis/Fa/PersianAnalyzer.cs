using Lucene.Analysis.Ar;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Fa;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for Persian.
/// </para>
/// <para>
/// This Analyzer uses <see cref="PersianCharFilter"/> which implies tokenizing around zero-width
/// non-joiner in addition to whitespace. Some persian-specific variant forms (such as farsi yeh and
/// keheh) are standardized. "Stemming" is accomplished via stopwords.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class PersianAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// <para>
    /// File containing default Persian stopwords.
    /// </para>
    /// <para>
    /// Default stopword list is from http://members.unine.ch/jacques.savoy/clef/index.html The
    /// stopword list is BSD-Licensed.
    /// </para>
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Fa.stopwords.txt";
    /// <summary>
    /// The comment character in the stopwords file. All lines prefixed with this will be ignored
    /// </summary>
    public static readonly string STOPWORDS_COMMENT = "#";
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
    /// static final set the first time.;
    /// </summary>
    private class DefaultSetHolder
    {
        internal static readonly CharArraySet DEFAULT_STOP_SET;
        static DefaultSetHolder()
        {
            try
            {
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(PersianAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), STOPWORDS_COMMENT);
            }
            catch (IOException ex)
            {
                // default set should always be present as it is part of the
                // distribution (JAR)
                throw new IOException("Unable to load default stopword set", ex);
            }
        }
    }

    private readonly CharArraySet stemExclusionSet;
    /// <summary>
    /// Builds an analyzer with the default stop words: <see cref="DEFAULT_STOPWORD_FILE"/>.
    /// </summary>
    public PersianAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public PersianAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop word. If a none-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before <see cref="PersianStemFilter"/>.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public PersianAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <see cref="LowerCaseFilter"/>, <see cref="DecimalDigitFilter"/>,
    ///     <see cref="ArabicNormalizationFilter"/>, <see cref="PersianNormalizationFilter"/>, Persian Stop words,
    ///     and <see cref="PersianStemFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new DecimalDigitFilter(result);
        result = new ArabicNormalizationFilter(result);
        /* additional persian-specific normalization */
        result = new PersianNormalizationFilter(result);
        /*
         * the order here is important: the stopword list is normalized with the
         * above!
         */
        result = new StopFilter(result, stopwords);
        if (!stemExclusionSet.IsEmpty())
        {
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        }

        return new TokenStreamComponents(source, new PersianStemFilter(result));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new DecimalDigitFilter(result);
        result = new ArabicNormalizationFilter(result);
        /* additional persian-specific normalization */
        result = new PersianNormalizationFilter(result);
        return result;
    }

    /// <summary>
    /// Wraps the Reader with <see cref="PersianCharFilter"/>
    /// </summary>
    protected override TextReader InitReader(string fieldName, TextReader reader)
    {
        return new PersianCharFilter(reader);
    }
}
