using J2N.Threading.Atomic;
using Lucene.Store;

namespace Lucene.Misc.Store;

public class ByteTrackingIndexOutput : FilterIndexOutput
{
    private readonly AtomicInt64 byteTracker;
    private bool closed = false;
    public ByteTrackingIndexOutput(Lucene.Store.IndexOutput @out, AtomicInt64 byteTracker) : base("Byte tracking wrapper for: " + @out.GetName(), "ByteTrackingIndexOutput{" + @out.GetName() + "}", @out)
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
