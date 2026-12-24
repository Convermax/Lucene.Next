using J2N;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A {@link SortField} that wraps another one and disables document skipping based on indexed data
/// by always requesting a comparator with {@link Pruning#NONE}.
///
/// <p>Create instances with {@link SortField#withoutPruning(SortField)}.
///
/// <p>This is a search-time wrapper only: it cannot be used as an index sort, and {@link
/// #getIndexSorter()} throws {@link UnsupportedOperationException}. Index-sort early termination
/// still applies when searching with it against an index sorted by the wrapped field.
/// </summary>
/// <remarks>@lucene.experimental</remarks>
public sealed class NonPruningSortField : SortField
{
    private readonly SortField @delegate;

    internal NonPruningSortField(SortField @delegate) : base(@delegate.GetField(), @delegate.GetType(), @delegate.GetReverse(), @delegate.GetMissingValue(), @delegate.GetComparatorSource())
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    /// <summary>
    /// Returns the wrapped SortField
    /// </summary>
    public SortField GetDelegate()
    {
        return @delegate;
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return @delegate.GetComparator(numHits, Pruning.NONE);
    }

    public override SortField Rewrite(IndexSearcher searcher)
    {
        SortField rewritten = @delegate.Rewrite(searcher);
        return rewritten == @delegate ? this : SortField.WithoutPruning(rewritten);
    }

    public override bool NeedsScores()
    {
        return @delegate.NeedsScores();
    }

    /// <summary>
    /// Not supported: this SortField is for searching only. Index with the wrapped {@link
    /// #getDelegate() delegate} instead.
    /// </summary>
    /// <exception cref = "UnsupportedOperationException">always</exception>
    public override IndexSorter GetIndexSorter()
    {
        throw new NotSupportedException("withoutPruning sort fields can only be used at search time, not as an index sort");
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        return o is NonPruningSortField other && @delegate.Equals(other.@delegate);
    }

    public override int GetHashCode()
    {
        return 31 * @delegate.GetHashCode() + 1;
    }

    public override string ToString()
    {
        return @delegate + "(no pruning)";
    }
}
