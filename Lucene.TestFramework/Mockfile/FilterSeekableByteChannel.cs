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

    public override bool IsOpen()
    {
        return @delegate.IsOpen();
    }

    public override void Dispose()
    {
        @delegate.Dispose();
    }

    public override int Read(Special.ByteBuffer dst)
    {
        return @delegate.Read(dst);
    }

    public override int Write(Special.ByteBuffer src)
    {
        return @delegate.Write(src);
    }

    public override long Position()
    {
        return @delegate.Position();
    }

    public override SeekableByteChannel Position(long newPosition)
    {
        @delegate.Position(newPosition);
        return this;
    }

    public override long Size()
    {
        return @delegate.Size();
    }

    public override SeekableByteChannel Truncate(long size)
    {
        @delegate.Truncate(size);
        return this;
    }
}
