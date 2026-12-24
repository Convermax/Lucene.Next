namespace Lucene.Analysis.Standard;

/// <summary>
/// Filters <see cref="StandardTokenizer"/> with <see cref="Lucene.Analysis.LowerCaseFilter"/> and <see cref="Lucene.Analysis.StopFilter"/>, using a
/// configurable list of stop words.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class StandardAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Default maximum allowed token length
    /// </summary>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = 255;
    private int maxTokenLength = DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Builds an analyzer with the given stop words.
    /// </summary>
    /// <param name = "stopWords">stop words</param>
    public StandardAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with no stop words.
    /// </summary>
    public StandardAnalyzer() : this(CharArraySet.EMPTY_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name="stopwords">Reader to read stop words from</param>
    /// <seealso cref="Lucene.Analysis.WordlistLoader.GetWordSet(TextReader)"/>
    public StandardAnalyzer(StreamReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use <c>LengthFilter</c> to remove long tokens. The default
    /// is <see cref="Lucene.Analysis.Standard.StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH"/>.
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        maxTokenLength = length;
    }

    /// <summary>
    /// Returns the current maximum token length
    /// </summary>
    /// <seealso cref="SetMaxTokenLength"/>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        StandardTokenizer src = new StandardTokenizer();
        src.SetMaxTokenLength(maxTokenLength);
        TokenStream tok = new LowerCaseFilter(src);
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
