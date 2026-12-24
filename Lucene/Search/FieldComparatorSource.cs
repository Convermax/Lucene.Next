namespace Lucene.Search;

public interface FieldComparatorSource
{
    /// <summary>
    /// Creates a comparator for the field in the given index.
    /// </summary>
    /// <param name = "fieldname">Name of the field to create comparator for.</param>
    /// <returns>FieldComparator.</returns>
    FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed);
    int GetHashCode();
}
