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
public abstract class FieldInfosFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected FieldInfosFormat()
    {
    }

    /// <summary>
    /// Read the {@link FieldInfos} previously written with {@link #write}.
    /// </summary>
    public abstract FieldInfos Read(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, Org.Apache.Lucene.Store.IOContext iocontext);
    /// <summary>
    /// Writes the provided {@link FieldInfos} to the directory.
    /// </summary>
    public abstract void Write(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, Org.Apache.Lucene.Store.IOContext context);
}