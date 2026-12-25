namespace Lucene.Util.Bkd;

/// <summary>
/// Utility class to read buffered points from in-heap arrays.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class HeapPointReader : IPointReader
{
    private int curRead;
    private readonly int end;
    private readonly IntFunction<IPointValue> points;
    internal HeapPointReader(IntFunction<IPointValue> points, int start, int end)
    {
        curRead = start - 1;
        this.end = end;
        this.points = points;
    }

    public bool Next()
    {
        curRead++;
        return curRead < end;
    }

    public IPointValue PointValue()
    {
        return points(curRead);
    }

    public void Dispose()
    {
    }
}
