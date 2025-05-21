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

namespace Org.Apache.Lucene.Util;
public class RefCount<T>
{
    private readonly AtomicInt32 refCount = new AtomicInt32(1);
    protected readonly T @object;
    public RefCount(T @object)
    {
        this.@object = @object;
    }

    /// <summary>
    /// Called when reference counting hits 0. By default this method does nothing, but extensions can
    /// override to e.g. release resources attached to object that is managed by this class.
    /// </summary>
    protected virtual void Release()
    {
    }

    /// <summary>
    /// Decrements the reference counting of this object. When reference counting hits 0, calls {@link
    /// #release()}.
    /// </summary>
    public void DecRef()
    {
        int rc = refCount.DecrementAndGet();
        if (rc == 0)
        {
            bool success = false;
            try
            {
                Release();
                success = true;
            }
            finally
            {
                if (!success)
                {
                    // Put reference back on failure
                    refCount.IncrementAndGet();
                }
            }
        }
        else if (rc < 0)
        {
            throw new InvalidOperationException("too many decRef calls: refCount is " + rc + " after decrement");
        }
    }

    public T Get()
    {
        return @object;
    }

    /// <summary>
    /// Returns the current reference count.
    /// </summary>
    public int GetRefCount()
    {
        return refCount.Get();
    }

    /// <summary>
    /// Increments the reference count. Calls to this method must be matched with calls to {@link
    /// #decRef()}.
    /// </summary>
    public void IncRef()
    {
        refCount.IncrementAndGet();
    }
}