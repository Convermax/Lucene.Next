using Lucene.Util;

namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// Normalizes token text to lower case.
/// </para>
/// <para>
/// This class moved to Lucene Core, but a reference in the <c>analysis/common</c> module is
/// preserved for documentation purposes and consistency with filter factory.
/// </para>
/// </summary>
/// <remarks>See <c>Lucene.Analysis.LowerCaseFilter</c></remarks>
/// <seealso cref="LowerCaseFilterFactory"/>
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
