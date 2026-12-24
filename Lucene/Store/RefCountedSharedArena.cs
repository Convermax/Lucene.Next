namespace Lucene.Store;

/// <summary>
/// <para>
/// A reference counted shared Arena.
/// </para>
/// <para>
/// The purpose of this class is to allow a number of mmapped memory segments to be associated
/// with a single underlying arena in order to avoid closing the underlying arena until all segments
/// are closed. Typically, these memory segments belong to the same logical group, e.g. individual
/// files of the same index segment. We do this to avoid the expensive cost of closing a shared
/// Arena.
/// </para>
/// <para>
/// The reference count is increased by <c>Acquire()</c>, and decreased by <c>Release()</c>.
/// When the reference count reaches 0, then the underlying arena is closed and the given <c>onClose</c> consumer is called with this arena. No more references can be acquired.
/// </para>
/// <para>
/// The total number of acquires that can be obtained for the lifetime of an instance of this
/// class is 1024. When the total number of acquires is exhausted, then no more acquires are
/// permitted and <c>Acquire()</c> returns false. This is independent of the actual number of the
/// ref count.
/// </para>
/// </summary>
internal sealed class RefCountedSharedArena : Arena
{
    // default maximum permits
    internal static readonly int DEFAULT_MAX_PERMITS = 64;

    // the largest configurable number of permits, since the remaining permits are tracked in the high
    // 16 bits of the (signed) state
    internal static readonly int MAX_PERMITS = 0x7FFF;

    private static readonly int CLOSED = 0;
    // minimum value, beyond which permits are exhausted
    private static readonly int REMAINING_UNIT = 1 << 16;
    // acquire decrement; effectively decrements permits and increments ref count
    // 0xffff
    private static readonly int ACQUIRE_DECREMENT = REMAINING_UNIT - 1;
    private readonly string segmentName;
    // onClose could be called multiple times when the inner Arena's close fails with
    // IllegalStateException
    private readonly Action<RefCountedSharedArena> onClose;
    // high 16 bits contain the total remaining acquires; monotonically decreasing
    // low 16 bit contain the current ref count
    private readonly AtomicInt32 state;
    internal RefCountedSharedArena(string segmentName, Action<RefCountedSharedArena> onClose) : this(segmentName, onClose, DEFAULT_MAX_PERMITS)
    {
    }

    internal RefCountedSharedArena(string segmentName, Action<RefCountedSharedArena> onClose, int maxPermits)
    {
        if (ValidMaxPermits(maxPermits) == false)
        {
            throw new ArgumentException("invalid max permits: " + maxPermits);
        }

        this.segmentName = segmentName;
        this.onClose = onClose;
        this.state = new AtomicInt32(maxPermits << 16);
    }

    internal static bool ValidMaxPermits(int v)
    {
        return v > 0 && v <= MAX_PERMITS;
    }

    // for debugging
    internal string GetSegmentName()
    {
        return segmentName;
    }

    /// <summary>
    /// Returns true if the ref count has been increased. Otherwise, false if there are no remaining
    /// acquires.
    /// </summary>
    internal bool Acquire()
    {
        int value;
        while (true)
        {
            value = state.Get();
            if (value < REMAINING_UNIT)
            {
                return false;
            }

            if (this.state.CompareAndSet(value, value - ACQUIRE_DECREMENT))
            {
                return true;
            }
        }
    }

    /// <summary>
    /// Decrements the ref count.
    /// </summary>
    internal void Release()
    {
        while (true)
        {
            int value = state.Get();
            int count = value & 0xFFFF;
            int newValue = count <= 1 ? CLOSED : value - 1;
            if (this.state.CompareAndSet(value, newValue))
            {
                if (newValue == CLOSED)
                {
                    onClose(this);
                    // The segments subscribe to this arena itself, so its own disposal unmaps them.
                    base.Dispose();
                }

                return;
            }
        }
    }

    public override void Dispose()
    {
        Release();
    }

    public MemorySegment Allocate(long byteSize, long byteAlignment)
    {
        throw new NotSupportedException();
    }

    // equals and hashCode are intentionally identity based and final: MMapDirectory's
    // arenas.remove(key, arena) relies on that.
    public sealed override bool Equals(object obj)
    {
        return base.Equals(obj);
    }

    public sealed override int GetHashCode()
    {
        return base.GetHashCode();
    }

    public override string ToString()
    {
        return "RefCountedArena[segmentName=" + segmentName + ", value=" + state.Get() + "]";
    }
}
