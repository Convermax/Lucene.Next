using Lucene.Util;

namespace Lucene.Analysis.Core;

[IgnoreRandomChains(reason: "clones of core's filters")]
public sealed class LowerCaseFilter : Lucene.Analysis.LowerCaseFilter
{
    /// <summary>
    /// Create a new LowerCaseFilter, that normalizes token text to lower case.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    public LowerCaseFilter(TokenStream @in) : base(@in)
    {
    }
}
