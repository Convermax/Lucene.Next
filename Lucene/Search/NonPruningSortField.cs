using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="SortField"/> that wraps another one and disables document skipping based on indexed data
/// by always requesting a comparator with <see cref="Pruning.None"/>.
/// </para>
/// <para>
/// Create instances with <see cref="SortField.WithoutPruning(SortField)"/>.
/// </para>
/// <para>
/// This is a search-time wrapper only: it cannot be used as an index sort, and <c>GetIndexSorter()</c> throws <see cref="NotSupportedException"/>. Index-sort early termination
/// still applies when searching with it against an index sorted by the wrapped field.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
        return @delegate.GetComparator(numHits, Pruning.None);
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
    /// Not supported: this SortField is for searching only. Index with the wrapped <see cref="GetDelegate()">delegate</see> instead.
    /// </summary>
    /// <exception cref="NotSupportedException">always</exception>
    public override IIndexSorter GetIndexSorter()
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
