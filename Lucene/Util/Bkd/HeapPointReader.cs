namespace Lucene.Util.Bkd;

/// <summary>
/// Utility class to read buffered points from in-heap arrays.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class HeapPointReader : PointReader
{
    private int curRead;
    private readonly int end;
    private readonly IntFunction<PointValue> points;
    internal HeapPointReader(IntFunction<PointValue> points, int start, int end)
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

    public PointValue PointValue()
    {
        return points(curRead);
    }

    public void Dispose()
    {
    }
}
