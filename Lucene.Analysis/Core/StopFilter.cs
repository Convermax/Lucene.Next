using Lucene.Util;

namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// Removes stop words from a token stream.
/// </para>
/// <para>
/// This class moved to Lucene Core, but a reference in the <c>analysis/common</c> module is
/// preserved for documentation purposes and consistency with filter factory.
/// </para>
/// </summary>
/// <remarks>See <c>Lucene.Analysis.StopFilter</c></remarks>
/// <seealso cref="StopFilterFactory"/>
[IgnoreRandomChains(reason: "clones of core's filters")]
public sealed class StopFilter : Lucene.Analysis.StopFilter
{
    /// <summary>
    /// Constructs a filter which removes words from the input TokenStream that are named in the Set.
    /// </summary>
    /// <param name="in">Input stream</param>
    /// <param name="stopWords">A <see cref="Lucene.Analysis.CharArraySet"/> representing the stopwords.</param>
    /// <remarks>See <c>MakeStopSet(string[])</c></remarks>
    public StopFilter(TokenStream @in, CharArraySet stopWords) : base(@in, stopWords)
    {
    }
}
