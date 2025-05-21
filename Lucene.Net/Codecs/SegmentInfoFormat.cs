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
public abstract class SegmentInfoFormat
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected SegmentInfoFormat()
    {
    }

    /// <summary>
    /// Read {@link SegmentInfo} data from a directory.
    /// </summary>
    /// <param name = "directory">directory to read from</param>
    /// <param name = "segmentName">name of the segment to read</param>
    /// <param name = "segmentID">expected identifier for the segment</param>
    /// <returns>infos instance to be populated with data</returns>
    /// <exception cref = "IOException">If an I/O error occurs</exception>
    public abstract Org.Apache.Lucene.Index.SegmentInfo Read(Org.Apache.Lucene.Store.Directory directory, string segmentName, byte[] segmentID, Org.Apache.Lucene.Store.IOContext context);
    /// <summary>
    /// Write {@link SegmentInfo} data. The codec must add its SegmentInfo filename(s) to {@code info}
    /// before doing i/o.
    /// </summary>
    /// <exception cref = "IOException">If an I/O error occurs</exception>
    public abstract void Write(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo info, Org.Apache.Lucene.Store.IOContext ioContext);
}