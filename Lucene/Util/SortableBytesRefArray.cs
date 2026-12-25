namespace Lucene.Util;

internal interface ISortableBytesRefArray
{
    /// <summary>
    /// Append a new value
    /// </summary>
    int Append(BytesRef bytes);
    /// <summary>
    /// Clear all previously stored values
    /// </summary>
    void Clear();
    /// <summary>
    /// Returns the number of values appended so far
    /// </summary>
    int Count { get; }
    /// <summary>
    /// Sort all values by the provided comparator and return an iterator over the sorted values
    /// </summary>
    IBytesRefIterator GetEnumerator(IComparer<BytesRef> comp);
}
