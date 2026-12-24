using J2N;

namespace Lucene.Util.Bkd;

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
