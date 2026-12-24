namespace Lucene.Util.Bkd;

public interface PointWriter : IDisposable
{
    /// <summary>
    /// Add a new point from the packed value and docId
    /// </summary>
    void Append(byte[] packedValue, int docID);
    /// <summary>
    /// Add a new point from a {@link PointValue}
    /// </summary>
    void Append(PointValue pointValue);
    /// <summary>
    /// Returns a {@link PointReader} iterator to step through all previously added points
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
