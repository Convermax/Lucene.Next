using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
internal sealed class RefCountedSharedArena : Arena
{
    // default maximum permits
    internal static readonly int DEFAULT_MAX_PERMITS = 1024;
    private static readonly int CLOSED = 0;
    // minimum value, beyond which permits are exhausted
    private static readonly int REMAINING_UNIT = 1 << 16;
    // acquire decrement; effectively decrements permits and increments ref count
    // 0xffff
    private static readonly int ACQUIRE_DECREMENT = REMAINING_UNIT - 1;
    private readonly string segmentName;
    private readonly Runnable onClose;
    private readonly Arena arena;
    // high 16 bits contain the total remaining acquires; monotonically decreasing
    // low 16 bit contain the current ref count
    private readonly AtomicInt32 state;
    internal RefCountedSharedArena(string segmentName, Runnable onClose) : this(segmentName, onClose, DEFAULT_MAX_PERMITS)
    {
    }

    internal RefCountedSharedArena(string segmentName, Runnable onClose, int maxPermits)
    {
        if (ValidMaxPermits(maxPermits) == false)
        {
            throw new ArgumentException("invalid max permits: " + maxPermits);
        }

        this.segmentName = segmentName;
        this.onClose = onClose;
        this.arena = Arena.OfShared();
        this.state = new AtomicInt32(maxPermits << 16);
    }

    internal static bool ValidMaxPermits(int v)
    {
        return v > 0 && v <= 0x7FFF;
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
        int value;
        while (true)
        {
            value = state.Get();
            int count = value & 0xFFFF;
            if (count == 0)
            {
                throw new InvalidOperationException(value == CLOSED ? "closed" : "nothing to release");
            }

            int newValue = count == 1 ? CLOSED : value - 1;
            if (this.state.CompareAndSet(value, newValue))
            {
                if (newValue == CLOSED)
                {
                    onClose.Run();
                    arena.Dispose();
                }

                return;
            }
        }
    }

    public void Dispose()
    {
        Release();
    }

    public MemorySegment Allocate(long byteSize, long byteAlignment)
    {
        throw new NotSupportedException();
    }

    public MemorySegment.Scope Scope()
    {
        return arena.Scope();
    }

    public override string ToString()
    {
        return "RefCountedArena[segmentName=" + segmentName + ", value=" + state.Get() + ", arena=" + arena + "]";
    }
}