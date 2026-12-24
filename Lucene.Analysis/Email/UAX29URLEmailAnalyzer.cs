using Lucene.Analysis.En;
using Lucene.Analysis.Standard;

namespace Lucene.Analysis.Email;

/// <summary>
/// Filters <see cref="UAX29URLEmailTokenizer"/> with <c>Lucene.Analysis.LowerCaseFilter</c>
/// and <c>Lucene.Analysis.StopFilter</c>, using a list of English stop words.
/// </summary>
/// <remarks>Since: 3.6.0</remarks>
public sealed class UAX29URLEmailAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Default maximum allowed token length
    /// </summary>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH;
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
    public UAX29URLEmailAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the default stop words (<see cref="STOP_WORDS_SET"/>).
    /// </summary>
    public UAX29URLEmailAnalyzer() : this(STOP_WORDS_SET)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name = "stopwords">Reader to read stop words from</param>
    /// <remarks>@seeorg.apache.lucene.analysis.WordlistLoader#getWordSet(java.io.Reader)</remarks>
    public UAX29URLEmailAnalyzer(TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use <c>LengthFilter</c> to remove long tokens. The default
    /// is <see cref="Lucene.Analysis.Email.UAX29URLEmailAnalyzer.DEFAULT_MAX_TOKEN_LENGTH"/>.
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
        UAX29URLEmailTokenizer src = new UAX29URLEmailTokenizer();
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
