namespace Lucene.Search.Grouping;

/// <summary>
/// Expert: representation of a group in <see cref="FirstPassGroupingCollector{T}"/>, tracking the top doc and
/// <see cref="FieldComparator"/> slot.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class CollectedSearchGroup<T> : SearchGroup<T>
{
    internal int topDoc;
    internal int comparatorSlot;
    internal int number; // GroupSelector.CurrentNumber
}
