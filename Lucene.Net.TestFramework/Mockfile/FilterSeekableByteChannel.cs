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

namespace Org.Apache.Lucene.Tests.Mockfile;
public class FilterSeekableByteChannel : SeekableByteChannel
{
    /// <summary>
    /// The underlying {@code SeekableByteChannel} instance.
    /// </summary>
    protected readonly SeekableByteChannel @delegate;
    /// <summary>
    /// Construct a {@code FilterSeekableByteChannel} based on the specified base channel.
    /// 
    /// <p>Note that base channel is closed if this channel is closed.
    /// </summary>
    /// <param name = "delegate">specified base channel.</param>
    public FilterSeekableByteChannel(SeekableByteChannel @delegate)
    {
        this.@delegate = @delegate;
    }

    public virtual bool IsOpen()
    {
        return @delegate.IsOpen();
    }

    public virtual void Dispose()
    {
        @delegate.Dispose();
    }

    public virtual int Read(ByteBuffer dst)
    {
        return @delegate.Read(dst);
    }

    public virtual int Write(ByteBuffer src)
    {
        return @delegate.Write(src);
    }

    public virtual long Position()
    {
        return @delegate.Position();
    }

    public virtual SeekableByteChannel Position(long newPosition)
    {
        @delegate.Position(newPosition);
        return this;
    }

    public virtual long Size()
    {
        return @delegate.Count();
    }

    public virtual SeekableByteChannel Truncate(long size)
    {
        @delegate.Truncate(size);
        return this;
    }
}
