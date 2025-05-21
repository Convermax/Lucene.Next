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

namespace Lucene.Tests.Mockfile;
public class DisableFsyncFS : FilterFileSystemProvider
{
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    public DisableFsyncFS(FileSystem @delegate) : base("disablefsync://", @delegate)
    {
    }

    public override FileChannel NewFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        return new AnonymousFilterFileChannel(base.NewFileChannel(path, options, attrs));
    }

    private sealed class AnonymousFilterFileChannel : FilterFileChannel
    {
        public AnonymousFilterFileChannel(FileChannel @delegate) : base(@delegate)
        {
        }

        public override void Force(bool metaData)
        {
        }
    }

    public override AsynchronousFileChannel NewAsynchronousFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, ExecutorService executor, params FileAttribute<object>[] attrs)
    {
        return new AnonymousFilterAsynchronousFileChannel(base.NewAsynchronousFileChannel(path, options, executor, attrs));
    }

    private sealed class AnonymousFilterAsynchronousFileChannel : FilterAsynchronousFileChannel
    {
        public AnonymousFilterAsynchronousFileChannel(AsynchronousFileChannel @delegate) : base(@delegate)
        {
        }

        public override void Force(bool metaData)
        {
        }
    }
}