using Lucene.Analysis.En;

namespace Lucene.Analysis.Classic;

/// <summary>
/// <para>
/// Filters <see cref="ClassicTokenizer"/> with <see cref="ClassicFilter"/>, <c>LowerCaseFilter</c> and <c>StopFilter</c>, using a list of English stop words.
/// </para>
/// <para>
/// ClassicAnalyzer was named StandardAnalyzer in Lucene versions prior to 3.1. As of 3.1, <see cref="Lucene.Analysis.Standard.StandardAnalyzer"/> implements Unicode text segmentation, as specified by UAX#29.
/// </para>
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class ClassicAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Default maximum allowed token length
    /// </summary>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = 255;
    private int maxTokenLength = DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// An unmodifiable set containing some common English words that are usually not useful for
    /// searching.
    /// </summary>
    public static readonly CharArraySet STOP_WORDS_SET = EnglishAnalyzer.ENGLISH_STOP_WORDS_SET;
    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopWords">stop words</param>
    public ClassicAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the default stop words (<see cref="STOP_WORDS_SET"/>).
    /// </summary>
    public ClassicAnalyzer() : this(STOP_WORDS_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name="stopwords">Reader to read stop words from</param>
    /// <seealso cref="Lucene.Analysis.WordlistLoader.GetWordSet(TextReader)"/>
    public ClassicAnalyzer(TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Set maximum allowed token length. If a token is seen that exceeds this length then it is
    /// discarded. This setting only takes effect the next time tokenStream or tokenStream is called.
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        maxTokenLength = length;
    }

    /// <seealso cref="SetMaxTokenLength"/>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        ClassicTokenizer src = new ClassicTokenizer();
        src.SetMaxTokenLength(maxTokenLength);
        TokenStream tok = new ClassicFilter(src);
        tok = new LowerCaseFilter(tok);
        tok = new StopFilter(tok, stopwords);
        return new TokenStreamComponents((r) =>
        {
            src.SetMaxTokenLength(this.maxTokenLength);
            src.SetReader(r);
        }, tok);
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
