using Lucene.Index;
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

namespace Lucene.Codecs;
public abstract class PostingsReaderBase : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PostingsReaderBase()
    {
    }

    /// <summary>
    /// Performs any initialization, such as reading and verifying the header from the provided terms
    /// dictionary {@link IndexInput}.
    /// </summary>
    public abstract void Init(IndexInput termsIn, SegmentReadState state);
    /// <summary>
    /// Return a newly created empty TermState
    /// </summary>
    public abstract BlockTermState NewTermState();
    /// <summary>
    /// Actually decode metadata for next term
    /// </summary>
    /// <remarks>@seePostingsWriterBase#encodeTerm</remarks>
    public abstract void DecodeTerm(Lucene.Store.DataInput @in, FieldInfo fieldInfo, BlockTermState state, bool absolute);
    /// <summary>
    /// Must fully consume state, since after this call that TermState may be reused.
    /// </summary>
    public abstract PostingsEnum Postings(FieldInfo fieldInfo, BlockTermState state, PostingsEnum reuse, int flags);
    /// <summary>
    /// Return a {@link ImpactsEnum} that computes impacts with {@code scorer}.
    /// </summary>
    /// <remarks>@see#postings(FieldInfo, BlockTermState, PostingsEnum, int)</remarks>
    public abstract ImpactsEnum Impacts(FieldInfo fieldInfo, BlockTermState state, int flags);
    /// <summary>
    /// Checks consistency of this reader.
    /// 
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files. A {@code OneMerge} can be provided so that expensive checksum
    /// computations can be periodically interrupted when the merge is aborted.
    /// </summary>
    /// <param name="merge">the merge to check for abort, or {@code null} for non-interruptible behavior</param>
    public abstract void CheckIntegrity(MergePolicy.OneMerge merge);
    public abstract void Dispose();
}