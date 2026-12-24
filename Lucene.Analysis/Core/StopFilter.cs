using Lucene.Util;

namespace Lucene.Analysis.Core;

[IgnoreRandomChains(reason: "clones of core's filters")]
public sealed class StopFilter : Lucene.Analysis.StopFilter
{
    /// <summary>
    /// Constructs a filter which removes words from the input TokenStream that are named in the Set.
    /// </summary>
    /// <param name = "in">Input stream</param>
    /// <param name = "stopWords">A {@link CharArraySet} representing the stopwords.</param>
    /// <remarks>@see#makeStopSet(java.lang.String...)</remarks>
    public StopFilter(TokenStream @in, CharArraySet stopWords) : base(@in, stopWords)
    {
    }
}
