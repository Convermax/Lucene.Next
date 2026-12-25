namespace Lucene.Util.Bkd;

/// <summary>
/// Appends many points, and then at the end provides a <see cref="IPointReader"/> to iterate those points.
/// This abstracts away whether we write to disk, or use simple arrays in heap.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IPointWriter : IDisposable
{
    /// <summary>
    /// Add a new point from the packed value and docId
    /// </summary>
    void Append(byte[] packedValue, int docID);
    /// <summary>
    /// Add a new point from a <see cref="IPointValue"/>
    /// </summary>
    void Append(IPointValue pointValue);
    /// <summary>
    /// Returns a <see cref="IPointReader"/> iterator to step through all previously added points
    /// </summary>
    IPointReader GetReader(long startPoint, long length);
    /// <summary>
    /// Return the number of points in this writer
    /// </summary>
    long Count { get; }
    /// <summary>
    /// Removes any temp files behind this writer
    /// </summary>
    void Destroy();
}
