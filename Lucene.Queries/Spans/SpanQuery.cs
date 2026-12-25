using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// Base class for span-based queries.
/// </summary>
public abstract class SpanQuery : Query
{
    /// <summary>
    /// Returns the name of the field matched by this query.
    /// </summary>
    public abstract string Field { get; }
    public abstract override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost);
    /// <summary>
    /// Build a map of terms to <see cref="TermStates"/>, for use in constructing SpanWeights
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static IDictionary<Term, TermStates> GetTermStates(params SpanWeight[] weights)
    {
        IDictionary<Term, TermStates> terms = new TreeMap<Term, TermStates>();
        foreach (SpanWeight w in weights)
        {
            w.ExtractTermStates(terms);
        }

        return terms;
    }

    /// <summary>
    /// Build a map of terms to <see cref="TermStates"/>, for use in constructing SpanWeights
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static IDictionary<Term, TermStates> GetTermStates(ICollection<SpanWeight> weights)
    {
        IDictionary<Term, TermStates> terms = new TreeMap<Term, TermStates>();
        foreach (SpanWeight w in weights)
        {
            w.ExtractTermStates(terms);
        }

        return terms;
    }
}
