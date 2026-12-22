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
public abstract class FilterOutputStream2 : System.IO.Stream, IDisposable
{
    /// <summary>
    /// The underlying {@code OutputStream} instance.
    /// </summary>
    protected readonly System.IO.Stream @delegate;
    /// <summary>
    /// Construct a {@code FilterOutputStream2} based on the specified base stream.
    /// 
    /// <p>Note that base stream is closed if this stream is closed.
    /// </summary>
    /// <param name = "delegate">specified base stream.</param>
    public FilterOutputStream2(System.IO.Stream @delegate)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    public virtual void Write(byte[] b)
    {
        @delegate.Write(b);
    }

    public override void Write(byte[] b, int off, int len)
    {
        @delegate.Write(b, off, len);
    }

    public override void Flush()
    {
        @delegate.Flush();
    }

    public virtual void Dispose()
    {
        @delegate.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Dispose();
        }
        base.Dispose(disposing);
    }

    public virtual void Write(int b)
    {
        @delegate.Write(b);
    }

    public override bool CanRead => false;

    public override bool CanSeek => @delegate.CanSeek;

    public override bool CanWrite => @delegate.CanWrite;

    public override long Length => @delegate.Length;

    public override long Position { get => @delegate.Position; set => @delegate.Position = value; }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, System.IO.SeekOrigin origin) => @delegate.Seek(offset, origin);

    public override void SetLength(long value) => @delegate.SetLength(value);
}