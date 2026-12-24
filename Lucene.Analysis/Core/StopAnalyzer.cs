namespace Lucene.Analysis.Core;

public sealed class StopAnalyzer : StopwordAnalyzerBase
{
    /// <summary>
    /// Builds an analyzer with the stop words from the given set.
    /// </summary>
    /// <param name = "stopWords">Set of stop words</param>
    public StopAnalyzer(CharArraySet stopWords) : base(stopWords)
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given path.
    /// </summary>
    /// <param name = "stopwordsFile">File to load stop words from</param>
    /// <remarks>@seeWordlistLoader#getWordSet(Reader)</remarks>
    public StopAnalyzer(System.IO.DirectoryInfo stopwordsFile) : this(LoadStopwordSet(stopwordsFile))
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name = "stopwords">Reader to load stop words from</param>
    /// <remarks>@seeWordlistLoader#getWordSet(Reader)</remarks>
    public StopAnalyzer(System.IO.TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Creates {@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} used to tokenize all
    /// the text in the provided {@link Reader}.
    /// </summary>
    /// <returns>{@link org.apache.lucene.analysis.Analyzer.TokenStreamComponents} built from a {@link
    ///     LetterTokenizer} filtered with {@link StopFilter}</returns>
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer source = new LetterTokenizer();
        return new TokenStreamComponents(source, new StopFilter(new LowerCaseFilter(source), stopwords));
    }

    public override TokenStream Normalize(string fieldName, TokenStream @in)
    {
        return new LowerCaseFilter(@in);
    }
}
