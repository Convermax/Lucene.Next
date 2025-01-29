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
public class FilterInputStream2 : System.IO.Stream,IDisposable
{
    /// <summary>
    /// The underlying {@code InputStream} instance.
    /// </summary>
    protected readonly System.IO.Stream @delegate;
    /// <summary>
    /// Construct a {@code FilterInputStream2} based on the specified base stream.
    /// 
    /// <p>Note that base stream is closed if this stream is closed.
    /// </summary>
    /// <param name = "delegate">specified base stream.</param>
    public FilterInputStream2(System.IO.Stream @delegate)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    public virtual int Read()
    {
        return @delegate.Read();
    }

    public virtual int Read(byte[] b)
    {
        return @delegate.Read(b);
    }

    public override int Read(byte[] b, int off, int len)
    {
        return @delegate.Read(b, off, len);
    }

    public virtual long Skip(long n)
    {
        return @delegate.Skip(n);
    }

    public virtual int Available()
    {
        return @delegate.Available();
    }

    public virtual void Dispose()
    {
        @delegate.Dispose();
    }

    public virtual void Mark(int readlimit)
    {
        lock (this)
        {
            @delegate.Mark(readlimit);
        }
    }

    public virtual void Reset()
    {
        lock (this)
        {
            @delegate.Reset();
        }
    }

    public virtual bool MarkSupported()
    {
        return @delegate.MarkSupported();
    }

    public override void Flush()
    {
        throw new NotImplementedException();
    }

    public override bool CanRead
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    public override long Position
    {
        set
        {
            throw new NotImplementedException();
        }
    }

    public override long Seek(long offset, System.IO.SeekOrigin origin)
    {
        throw new NotImplementedException();
    }

    public override bool CanWrite
    {
        throw new NotImplementedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotImplementedException();
    }

    public override void SetLength(long value)
    {
        throw new NotImplementedException();
    }

    public override void Flush()
    {
        throw new NotImplementedException();
    }

    public override bool CanSeek
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    public override long Length
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    public override long Position
    {
        get
        {
            throw new NotImplementedException();
        }
    }

    public override void SetLength(long value)
    {
        throw new NotImplementedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotImplementedException();
    }
}