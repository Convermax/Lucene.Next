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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Mockfile;
public class HandleLimitFS : HandleTrackingFS
{
    internal readonly int limit;
    internal readonly AtomicInt32 count = new AtomicInt32();
    /// <summary>
    /// Create a new instance, limiting the maximum number of open files to {@code limit}
    /// </summary>
    /// <param name = "delegate">delegate filesystem to wrap.</param>
    /// <param name = "limit">maximum number of open files.</param>
    public HandleLimitFS(FileSystem @delegate, int limit) : base("handlelimit://", @delegate)
    {
        this.limit = limit;
    }

    protected override void OnOpen(System.IO.DirectoryInfo path, object stream)
    {
        if (count.IncrementAndGet() > limit)
        {
            count.DecrementAndGet();
            throw new FileSystemException(path.ToString(), null, "Too many open files");
        }
    }

    protected override void OnClose(System.IO.DirectoryInfo path, object stream)
    {
        count.DecrementAndGet();
    }
}