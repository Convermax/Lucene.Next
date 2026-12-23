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
public abstract class DocValuesProducer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected DocValuesProducer()
    {
    }

    /// <summary>
    /// Returns {@link NumericDocValues} for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the doc values type of
    /// the given field is not {@link DocValuesType#NUMERIC}. The return value is never {@code null}.
    /// </summary>
    public abstract NumericDocValues GetNumeric(FieldInfo field);
    /// <summary>
    /// Returns {@link BinaryDocValues} for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the doc values type of
    /// the given field is not {@link DocValuesType#BINARY}. The return value is never {@code null}.
    /// </summary>
    public abstract BinaryDocValues GetBinary(FieldInfo field);
    /// <summary>
    /// Returns {@link SortedDocValues} for this field. The returned instance need not be thread-safe:
    /// it will only be used by a single thread. The behavior is undefined if the doc values type of
    /// the given field is not {@link DocValuesType#SORTED}. The return value is never {@code null}.
    /// </summary>
    public abstract SortedDocValues GetSorted(FieldInfo field);
    /// <summary>
    /// Returns {@link SortedNumericDocValues} for this field. The returned instance need not be
    /// thread-safe: it will only be used by a single thread. The behavior is undefined if the doc
    /// values type of the given field is not {@link DocValuesType#SORTED_NUMERIC}. The return value is
    /// never {@code null}.
    /// </summary>
    public abstract SortedNumericDocValues GetSortedNumeric(FieldInfo field);
    /// <summary>
    /// Returns {@link SortedSetDocValues} for this field. The returned instance need not be
    /// thread-safe: it will only be used by a single thread. The behavior is undefined if the doc
    /// values type of the given field is not {@link DocValuesType#SORTED_SET}. The return value is
    /// never {@code null}.
    /// </summary>
    public abstract SortedSetDocValues GetSortedSet(FieldInfo field);
    /// <summary>
    /// Returns a {@link DocValuesSkipper} for this field. The returned instance need not be
    /// thread-safe: it will only be used by a single thread. The return value is undefined if {@link
    /// FieldInfo#docValuesSkipIndexType()} returns {@link DocValuesSkipIndexType#NONE}.
    /// </summary>
    public abstract DocValuesSkipper GetSkipper(FieldInfo field);
    /// <summary>
    /// Checks consistency of this producer
    /// 
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A {@code OneMerge} can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </summary>
    /// <param name="merge">the merge to check for abort, or {@code null} for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    /// <summary>
    /// Returns an instance optimized for merging. This instance may only be consumed in the thread
    /// that called {@link #getMergeInstance()}.
    /// 
    /// <p>The default implementation returns {@code this}
    /// </summary>
    public virtual DocValuesProducer GetMergeInstance()
    {
        return this;
    }

    public abstract void Dispose();
}