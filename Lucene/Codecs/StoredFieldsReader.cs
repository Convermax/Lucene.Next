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
public abstract class StoredFieldsReader : StoredFields, ICloneable, IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected StoredFieldsReader()
    {
    }

    public abstract StoredFieldsReader Clone();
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
    /// Returns an instance optimized for merging. This instance may not be cloned.
    /// 
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual StoredFieldsReader GetMergeInstance()
    {
        return this;
    }

    /// <summary>
    /// Optional: release what {@link #getMergeInstance()} set up, once the merge is over. Whatever is
    /// not released here is released by {@link #close()}.
    ///
    /// <p>The default implementation is empty
    /// </summary>
    public virtual void FinishMerge()
    {
    }

    public abstract void Dispose();
    object System.ICloneable.Clone()
    {
        return Clone();
    }
}