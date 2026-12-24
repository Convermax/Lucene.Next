namespace Lucene.Util.Bkd;

public interface PointReader : IDisposable
{
    /// <summary>
    /// Returns false once iteration is done, else true.
    /// </summary>
    bool Next();
    /// <summary>
    /// Sets the packed value in the provided ByteRef
    /// </summary>
    PointValue PointValue();
}
