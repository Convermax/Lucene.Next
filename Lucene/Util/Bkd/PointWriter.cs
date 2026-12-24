namespace Lucene.Util.Bkd;

/// <summary>
/// Appends many points, and then at the end provides a <see cref="PointReader"/> to iterate those points.
/// This abstracts away whether we write to disk, or use simple arrays in heap.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface PointWriter : IDisposable
{
    /// <summary>
    /// Add a new point from the packed value and docId
    /// </summary>
    void Append(byte[] packedValue, int docID);
    /// <summary>
    /// Add a new point from a <see cref="PointValue"/>
    /// </summary>
    void Append(PointValue pointValue);
    /// <summary>
    /// Returns a <see cref="PointReader"/> iterator to step through all previously added points
    /// </summary>
    PointReader GetReader(long startPoint, long length);
    /// <summary>
    /// Return the number of points in this writer
    /// </summary>
    long Count();
    /// <summary>
    /// Removes any temp files behind this writer
    /// </summary>
    void Destroy();
}
