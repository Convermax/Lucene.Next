using Lucene.Index;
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

namespace Lucene.Codecs;
public abstract class PointsReader : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PointsReader()
    {
    }

    /// <summary>
    /// Checks consistency of this reader.
    /// 
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A {@code OneMerge} can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </summary>
    /// <param name="merge">the merge to check for abort, or {@code null} for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// Return {@link PointValues} for the given {@code field}. The behavior is undefined if the given
    /// field doesn't have points enabled on its {@link FieldInfo}.
    /// </summary>
    public abstract PointValues GetValues(string field);
    /// <summary>
    /// Returns an instance optimized for merging. This instance may only be used in the thread that
    /// acquires it.
    /// 
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual PointsReader GetMergeInstance()
    {
        return this;
    }

    public abstract void Dispose();
}