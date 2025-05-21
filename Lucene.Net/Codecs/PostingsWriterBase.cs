using Org.Apache.Lucene.Codecs.Lucene90.Blocktree;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs;
public abstract class PostingsWriterBase : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected PostingsWriterBase()
    {
    }

    /// <summary>
    /// Called once after startup, before any terms have been added. Implementations typically write a
    /// header to the provided {@code termsOut}.
    /// </summary>
    public abstract void Init(Org.Apache.Lucene.Store.IndexOutput termsOut, SegmentWriteState state);
    /// <summary>
    /// Write all postings for one term; use the provided {@link TermsEnum} to pull a {@link
    /// org.apache.lucene.index.PostingsEnum}. This method should not re-position the {@code
    /// TermsEnum}! It is already positioned on the term that should be written. This method must set
    /// the bit in the provided {@link FixedBitSet} for every docID written. If no docs were written,
    /// this method should return null, and the terms dict will skip the term.
    /// </summary>
    public abstract BlockTermState WriteTerm(BytesRef term, Org.Apache.Lucene.Index.TermsEnum termsEnum, FixedBitSet docsSeen, NormsProducer norms);
    /// <summary>
    /// Encode metadata as long[] and byte[]. {@code absolute} controls whether current term is delta
    /// encoded according to latest term. Usually elements in {@code longs} are file pointers, so each
    /// one always increases when a new term is consumed. {@code out} is used to write generic bytes,
    /// which are not monotonic.
    /// </summary>
    public abstract void EncodeTerm(Org.Apache.Lucene.Store.DataOutput @out, FieldInfo fieldInfo, BlockTermState state, bool absolute);
    /// <summary>
    /// Sets the current field for writing.
    /// </summary>
    public abstract void SetField(FieldInfo fieldInfo);
    public abstract void Dispose();
}