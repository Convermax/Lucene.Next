using Lucene.Analysis.Core;
using Lucene.Util;

namespace Lucene.Analysis.Th;

/// <summary>
/// <see cref="Lucene.Analysis.Analyzer"/> for Thai language. It uses <c>java.text.BreakIterator</c> to break words.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class ThaiAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// File containing default Thai stopwords.
    /// </summary>
    public static readonly string DEFAULT_STOPWORD_FILE = "Lucene.Analysis.Th.stopwords.txt";
    /// <summary>
    /// The comment character in the stopwords file. All lines prefixed with this will be ignored.
    /// </summary>
    private static readonly string STOPWORDS_COMMENT = "#";
    /// <summary>
    /// Returns an unmodifiable instance of the default stop words set.
    /// </summary>
    /// <returns>default stop words set.</returns>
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
                DEFAULT_STOP_SET = WordlistLoader.GetWordSet(IOUtils.RequireResourceNonNull(typeof(ThaiAnalyzer).GetResourceAsStream(DEFAULT_STOPWORD_FILE), DEFAULT_STOPWORD_FILE), STOPWORDS_COMMENT);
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
    public ThaiAnalyzer() : this(DefaultSetHolder.DEFAULT_STOP_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopwords">a stopword set</param>
    public ThaiAnalyzer(CharArraySet stopwords) : base(stopwords)
    {
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="ThaiTokenizer"/> filtered with <see cref="LowerCaseFilter"/>, <see cref="DecimalDigitFilter"/>, <see cref="ThaiNormalizationFilter"/>, <see cref="ThaiRepeatFilter"/> and <see cref="StopFilter"/></returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new ThaiTokenizer();
        TokenStream result = new LowerCaseFilter(source);
        result = new DecimalDigitFilter(result);
        result = new ThaiNormalizationFilter(result);
        result = new ThaiRepeatFilter(result);
        result = new StopFilter(result, stopwords);
        return new TokenStreamComponents(source, result);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        TokenStream result = new LowerCaseFilter(@in);
        result = new DecimalDigitFilter(result);
        result = new ThaiNormalizationFilter(result);
        return result;
    }

    /// <summary>
    /// Wraps the Reader with <see cref="ThaiCharFilter"/>
    /// </summary>
    protected override TextReader InitReader(string fieldName, TextReader reader)
    {
        return new ThaiCharFilter(reader);
    }

    protected override TextReader InitReaderForNormalization(string fieldName, TextReader reader)
    {
        return new ThaiCharFilter(reader);
    }
}
