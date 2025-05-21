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
public abstract class LiveDocsFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected LiveDocsFormat()
    {
    }

    /// <summary>
    /// Read live docs bits.
    /// </summary>
    public abstract Bits ReadLiveDocs(Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, Org.Apache.Lucene.Store.IOContext context);
    /// <summary>
    /// Persist live docs bits. Use {@link SegmentCommitInfo#getNextDelGen} to determine the generation
    /// of the deletes file you should write to.
    /// </summary>
    public abstract void WriteLiveDocs(Bits bits, Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Org.Apache.Lucene.Store.IOContext context);
    /// <summary>
    /// Records all files in use by this {@link SegmentCommitInfo} into the files argument.
    /// </summary>
    public abstract void Files(SegmentCommitInfo info, Collection<string> files);
}