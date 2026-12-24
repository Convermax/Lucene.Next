using Lucene.Store;

namespace Lucene.Misc.Store;

/// <summary>
/// An <see cref="IndexOutput"/> that wraps another instance and tracks the number of bytes written
/// </summary>
public class ByteTrackingIndexOutput : FilterIndexOutput
{
    private readonly AtomicInt64 byteTracker;
    private bool closed = false;
    protected internal ByteTrackingIndexOutput(IndexOutput @out, AtomicInt64 byteTracker) : base("Byte tracking wrapper for: " + @out.GetName(), "ByteTrackingIndexOutput{" + @out.GetName() + "}", @out)
    {
        this.byteTracker = byteTracker;
    }

    public override void Dispose()
    {
        if (closed)
        {
            @out.Dispose();
            return;
        }

        byteTracker.AddAndGet(@out.GetFilePointer());
        closed = true;
        @out.Dispose();
    }
}
