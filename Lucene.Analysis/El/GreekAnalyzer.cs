using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.El;

/// <summary>
/// <para>
/// <see cref="Lucene.Analysis.Analyzer"/> for the Greek language.
/// </para>
/// <para>
/// Supports an external list of stopwords (words that will not be indexed at all). A default set
/// of stopwords is used unless an alternative list is specified.
/// </para>
/// <para>
/// <b>NOTE</b>: This class uses the same <c>Lucene.Util.Version</c> dependent
/// settings as <see cref="StandardAnalyzer"/>.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class GreekAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Greek stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.El.stopwords.txt";
    /// <summary>
    /// Returns a set of default Greek-stopwords
    /// </summary>
    /// <returns>a set of default Greek-stopwords</returns>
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
                DEFAULT_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(GreekAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), "#");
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
    /// Builds an analyzer with the default stop words.
    /// </summary>
    public GreekAnalyzer() : this(DefaultSetHolder.DEFAULT_SET)
    {
    }

    /// <summary>
    /// <para>
    /// Builds an analyzer with the given stop words.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> The stopwords set should be pre-processed with the logic of <see cref="GreekLowerCaseFilter"/> for best results.
    /// </para>
    /// </summary>
    /// <param name="stopwords">a stopword set</param>
    public GreekAnalyzer(CharArraySet stopwords) : base(stopwords)
    {
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="StandardTokenizer"/> filtered with <see cref="GreekLowerCaseFilter"/>, <c>StopFilter</c>, and
    ///     <see cref="GreekStemFilter"/></returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new StandardTokenizer();
        TokenStream result = new GreekLowerCaseFilter(source);
        result = new StopFilter(result, stopwords);
        result = new GreekStemFilter(result);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new GreekLowerCaseFilter(@in);
    }
}
