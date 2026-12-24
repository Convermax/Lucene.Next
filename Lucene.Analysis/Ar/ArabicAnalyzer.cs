using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Ar;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for Arabic.
/// </para>
/// <para>
/// This analyzer implements light-stemming as specified by: <i> Light Stemming for Arabic
/// Information Retrieval </i> http://www.mtholyoke.edu/~lballest/Pubs/arab_stem05.pdf
/// </para>
/// <para>
/// The analysis package contains three primary components:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="ArabicNormalizationFilter"/>: Arabic orthographic normalization.</description></item>
/// <item><description><see cref="ArabicStemFilter"/>: Arabic light stemming</description></item>
/// <item><description>Arabic stop words file: a set of default Arabic stop words.</description></item>
/// </list>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class ArabicAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// <para>
    /// File containing default Arabic stopwords.
    /// </para>
    /// <para>
    /// Default stopword list is from http://members.unine.ch/jacques.savoy/clef/index.html The
    /// stopword list is BSD-Licensed.
    /// </para>
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Ar.stopwords.txt";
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
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(ArabicAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), "#");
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
    public ArabicAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public ArabicAnalyzer(CharArraySet stopwords) : this(stopwords, CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop word. If a none-empty stem exclusion set is provided
    /// this analyzer will add a <see cref="SetKeywordMarkerFilter"/> before <see cref="ArabicStemFilter"/>.
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    /// <param name="stemExclusionSet">a set of terms not to be stemmed</param>
    public ArabicAnalyzer(CharArraySet stopwords, CharArraySet stemExclusionSet) : base(stopwords)
    {
        this.stemExclusionSet = CharArraySet.UnmodifiableSet(CharArraySet.Copy(stemExclusionSet));
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from an <see cref="StandardTokenizer"/> filtered with <see cref="LowerCaseFilter"/>, <see cref="DecimalDigitFilter"/>,
    ///     <see cref="StopFilter"/>, <see cref="ArabicNormalizationFilter"/>, <see cref="SetKeywordMarkerFilter"/> if a
    ///     stem exclusion set is provided and <see cref="ArabicStemFilter"/>.</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new DecimalDigitFilter(result);
        // the order here is important: the stopword list is not normalized!
        result = new StopFilter(result, stopwords);
        // TODO maybe we should make ArabicNormalization filter also KeywordAttribute aware?!
        result = new ArabicNormalizationFilter(result);
        if (!stemExclusionSet.IsEmpty())
        {
            result = new SetKeywordMarkerFilter(result, stemExclusionSet);
        }

        return new TokenStreamComponents(source, new ArabicStemFilter(result));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new DecimalDigitFilter(result);
        result = new ArabicNormalizationFilter(result);
        return result;
    }
}
