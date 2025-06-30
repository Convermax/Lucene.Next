using Lucene.Store;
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

namespace Lucene.Misc.Store;
public class ByteTrackingIndexOutput : FilterIndexOutput
{
    private readonly AtomicInt64 byteTracker;
    private bool closed = false;
    protected ByteTrackingIndexOutput(Lucene.Store.IndexOutput @out, AtomicInt64 byteTracker) : base("Byte tracking wrapper for: " + @out.GetName(), "ByteTrackingIndexOutput{" + @out.GetName() + "}", @out)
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