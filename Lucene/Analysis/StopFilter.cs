using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis;

/// <summary>
/// Removes stop words from a token stream.
/// </summary>
public class StopFilter : FilteringTokenFilter
{
    private readonly CharArraySet stopWords;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Constructs a filter which removes words from the input TokenStream that are named in the Set.
    /// </summary>
    /// <param name="in">Input stream</param>
    /// <param name="stopWords">A <see cref="CharArraySet"/> representing the stopwords.</param>
    /// <seealso cref="MakeStopSet(string[])"/>
    public StopFilter(TokenStream @in, CharArraySet stopWords) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        this.stopWords = Objects.RequireNonNull(stopWords, "stopWords");
    }

    /// <summary>
    /// Builds a Set from an array of stop words, appropriate for passing into the StopFilter
    /// constructor. This permits this stopWords construction to be cached once when an Analyzer is
    /// constructed.
    /// </summary>
    /// <param name="stopWords">An array of stopwords</param>
    /// <seealso cref="MakeStopSet(string[], bool)">passing false to ignoreCase</seealso>
    public static CharArraySet MakeStopSet(params string[] stopWords)
    {
        return MakeStopSet(stopWords, false);
    }

    /// <summary>
    /// Builds a Set from an array of stop words, appropriate for passing into the StopFilter
    /// constructor. This permits this stopWords construction to be cached once when an Analyzer is
    /// constructed.
    /// </summary>
    /// <param name="stopWords">A List of Strings or char[] or any other toString()-able list representing the
    ///     stopwords</param>
    /// <returns>A Set (<see cref="CharArraySet"/>) containing the words</returns>
    /// <seealso cref="MakeStopSet(string[], bool)">passing false to ignoreCase</seealso>
    public static CharArraySet MakeStopSet(IList<string> stopWords)
    {
        return MakeStopSet(stopWords, false);
    }

    /// <summary>
    /// Creates a stopword set from the given stopword array.
    /// </summary>
    /// <param name = "stopWords">An array of stopwords</param>
    /// <param name = "ignoreCase">If true, all words are lower cased first.</param>
    /// <returns>a Set containing the words</returns>
    public static CharArraySet MakeStopSet(string[] stopWords, bool ignoreCase)
    {
        return MakeStopSet(Arrays.AsList(Objects.RequireNonNull(stopWords, "stopWords")), ignoreCase);
    }

    /// <summary>
    /// Creates a stopword set from the given stopword list.
    /// </summary>
    /// <param name="stopWords">A List of Strings or char[] or any other toString()-able list representing the
    ///     stopwords</param>
    /// <param name="ignoreCase">if true, all words are lower cased first</param>
    /// <returns>A Set (<see cref="CharArraySet"/>) containing the words</returns>
    public static CharArraySet MakeStopSet(IList<string> stopWords, bool ignoreCase)
    {
        Objects.RequireNonNull(stopWords, "stopWords");
        CharArraySet stopSet = new CharArraySet(stopWords.Count, ignoreCase);
        stopSet.AddAll(stopWords);
        return stopSet;
    }

    /// <summary>
    /// Returns the next input Token whose term() is not a stop word.
    /// </summary>
    protected override bool Accept()
    {
        return !stopWords.Contains(termAtt.Buffer, 0, termAtt.Length);
    }
}
