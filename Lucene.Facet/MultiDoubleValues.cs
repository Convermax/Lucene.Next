using Lucene.Search;

namespace Lucene.Facet;

/// <summary>
/// <para>
/// Per-segment, per-document double values, which can be calculated at search-time. Documents may
/// produce multiple values. See also <see cref="DoubleValues"/> for a single-valued version.
/// </para>
/// <para>
/// Currently meant only for use within the faceting module. Could be further generalized and made
/// available for more use-cases outside faceting if there is a desire to do so.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class MultiDoubleValues
{
    /// <summary>
    /// Instantiates a new MultiDoubleValues
    /// </summary>
    public MultiDoubleValues()
    {
    }

    /// <summary>
    /// Retrieves the number of values for the current document. This must always be greater than zero.
    /// It is illegal to call this method after <see cref="AdvanceExact(int)"/> returned <c>false</c>.
    /// </summary>
    public abstract long ValueCount { get; }

    /// <summary>
    /// Iterates to the next value in the current document. Do not call this more than <see cref="ValueCount"/> times for the document.
    /// </summary>
    public abstract double NextValue();

    /// <summary>
    /// Advance to exactly <c>doc</c> and return whether <c>doc</c> has a value.
    /// </summary>
    public abstract bool AdvanceExact(int doc);
}
