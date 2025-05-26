using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
public abstract class CompoundFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
     // Explicitly declared so that we have non-empty javadoc
    protected CompoundFormat()
    {
    }

    // TODO: this is very minimal. If we need more methods,
    // we can add 'producer' classes.
    /// <summary>
    /// Returns a Directory view (read-only) for the compound files in this segment
    /// </summary>
    public abstract CompoundDirectory GetCompoundReader(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context);
    /// <summary>
    /// Packs the provided segment's files into a compound format. All files referenced by the provided
    /// {@link SegmentInfo} must have {@link CodecUtil#writeIndexHeader} and {@link
    /// CodecUtil#writeFooter}.
    /// </summary>
    public abstract void Write(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context);
}