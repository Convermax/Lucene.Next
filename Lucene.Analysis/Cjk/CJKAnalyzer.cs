using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Cjk;

/// <summary>
/// An <see cref="Lucene.Analysis.Analyzer"/> that tokenizes text with <see cref="StandardTokenizer"/>, normalizes content with
/// <see cref="CJKWidthFilter"/>, folds case with <c>LowerCaseFilter</c>, forms bigrams of CJK with <see cref="CJKBigramFilter"/>, and filters stopwords with <c>StopFilter</c>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class CJKAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// <para>
    /// File containing default CJK stopwords.
    /// </para>
    /// <para>
    /// Currently it contains some common English words that are not usually useful for searching
    /// and some double-byte interpunctions.
    /// </para>
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Cjk.stopwords.txt";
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
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(CJKAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), "#");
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
    /// Builds an analyzer which removes words in <see cref="GetDefaultStopSet()"/>.
    /// </summary>
    public CJKAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public CJKAnalyzer(CharArraySet stopwords) : base(stopwords)
    {
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        // run the widthfilter first before bigramming, it sometimes combines characters.
        TokenStream result = new CJKWidthFilter(source);
        result = new LowerCaseFilter(result);
        result = new CJKBigramFilter(result);
        return new TokenStreamComponents(source, new StopFilter(result, stopwords));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new CJKWidthFilter(@in);
        result = new LowerCaseFilter(result);
        return result;
    }
}
