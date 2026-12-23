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

namespace Lucene.Index;
/// <summary>
/// Thrown when a single segment's {@code _N.si} file cannot be read, because it is missing or
/// corrupt, while the commit point that references it parsed far enough to name the segment.
///
/// <p>Unlike a plain {@link CorruptIndexException}, this carries the {@link #getSegmentName() name
/// of the affected segment}, so a caller such as {@link CheckIndex} can report which segment is
/// broken rather than only that something was. The root cause is always attached, since it is what
/// names the file on disk.
/// </summary>
/// <remarks>@lucene.internal</remarks>
public class CorruptSegmentInfoException : CorruptIndexException
{
    /// <summary>
    /// Name of the segment whose {@code .si} file could not be read.
    /// </summary>
    private readonly string segmentName;

    /// <summary>
    /// Create an exception naming the segment whose {@code .si} could not be read.
    /// </summary>
    /// <param name = "segmentName">name of the affected segment, must not be null</param>
    /// <param name = "message">description of what went wrong</param>
    /// <param name = "input">the input being read when the failure was detected</param>
    /// <param name = "cause">the underlying failure, must not be null</param>
    public CorruptSegmentInfoException(string segmentName, string message, DataInput input, Exception cause) : base(message, input, Objects.RequireNonNull(cause))
    {
        this.segmentName = Objects.RequireNonNull(segmentName);
    }

    /// <summary>
    /// Returns the name of the segment whose {@code .si} file could not be read.
    /// </summary>
    public virtual string GetSegmentName()
    {
        return segmentName;
    }
}
