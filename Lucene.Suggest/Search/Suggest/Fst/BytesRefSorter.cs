using Lucene.Util;

namespace Lucene.Search.Suggest.Fst;

/// <summary>
/// Collects <see cref="BytesRef"/> and then allows one to iterate over their sorted order. Implementations
/// of this interface will be called in a single-threaded scenario.
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public interface IBytesRefSorter
{
    /// <summary>
    /// Adds a single suggestion entry (possibly compound with its bucket).
    /// </summary>
    /// <exception cref="IOException">If an I/O exception occurs.</exception>
    /// <exception cref="InvalidOperationException">If an addition attempt is performed after a call to <see cref="GetIterator()"/> has been made.</exception>
    void Add(BytesRef utf8);

    /// <summary>
    /// Sorts the entries added in <see cref="Add(BytesRef)"/> and returns an iterator over all sorted
    /// entries.
    /// </summary>
    /// <exception cref="IOException">If an I/O exception occurs.</exception>
    IBytesRefIterator GetIterator();

    /// <summary>
    /// Comparator used to determine the sort order of entries.
    /// </summary>
    IComparer<BytesRef> Comparator { get; }
}
