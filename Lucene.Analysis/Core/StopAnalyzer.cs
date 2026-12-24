namespace Lucene.Analysis.Core;

/// <summary>
/// Filters <see cref="LetterTokenizer"/> with <see cref="LowerCaseFilter"/> and <see cref="StopFilter"/>.
/// </summary>
/// <remarks>Since: 3.1</remarks>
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
    /// <param name="stopwordsFile">File to load stop words from</param>
    /// <seealso cref="Lucene.Analysis.WordlistLoader.GetWordSet(TextReader)"/>
    public StopAnalyzer(DirectoryInfo stopwordsFile) : this(LoadStopwordSet(stopwordsFile))
    {
    }

    /// <summary>
    /// Builds an analyzer with the stop words from the given reader.
    /// </summary>
    /// <param name="stopwords">Reader to load stop words from</param>
    /// <seealso cref="Lucene.Analysis.WordlistLoader.GetWordSet(TextReader)"/>
    public StopAnalyzer(TextReader stopwords) : this(LoadStopwordSet(stopwords))
    {
    }

    /// <summary>
    /// Creates <c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> used to tokenize all
    /// the text in the provided <see cref="TextReader"/>.
    /// </summary>
    /// <returns><c>Lucene.Analysis.Analyzer.TokenStreamComponents</c> built from a <see cref="LetterTokenizer"/> filtered with <see cref="StopFilter"/></returns>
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
