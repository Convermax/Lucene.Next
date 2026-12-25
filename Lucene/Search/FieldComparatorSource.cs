namespace Lucene.Search;

/// <summary>
/// Provides a <c>FieldComparator</c> for custom field sorting.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IFieldComparatorSource
{
    /// <summary>
    /// Creates a comparator for the field in the given index.
    /// </summary>
    /// <param name = "fieldname">Name of the field to create comparator for.</param>
    /// <returns>FieldComparator.</returns>
    FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed);
    int GetHashCode();
}
