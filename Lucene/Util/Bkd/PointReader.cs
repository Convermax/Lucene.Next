namespace Lucene.Util.Bkd;

/// <summary>
/// One pass iterator through all points previously written with a <see cref="IPointWriter"/>, abstracting
/// away whether points are read from (offline) disk or simple arrays in heap.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IPointReader : IDisposable
{
    /// <summary>
    /// Returns false once iteration is done, else true.
    /// </summary>
    bool Next();
    /// <summary>
    /// Sets the packed value in the provided ByteRef
    /// </summary>
    IPointValue PointValue { get; }
}
