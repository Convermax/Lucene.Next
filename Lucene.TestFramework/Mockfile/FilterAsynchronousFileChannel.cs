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
public class FilterAsynchronousFileChannel : AsynchronousFileChannel
{
    /// <summary>
    /// The underlying {@code AsynchronousFileChannel} instance.
    /// </summary>
    protected readonly AsynchronousFileChannel @delegate;
    /// <summary>
    /// Construct a {@code FilterAsynchronousFileChannel} based on the specified base channel.
    /// 
    /// <p>Note that base channel is closed if this channel is closed.
    /// </summary>
    /// <param name = "delegate">specified base channel.</param>
    public FilterAsynchronousFileChannel(AsynchronousFileChannel @delegate)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    public override void Dispose()
    {
        @delegate.Dispose();
    }

    public override bool IsOpen()
    {
        return @delegate.IsOpen();
    }

    public override long Count()
    {
        return @delegate.Count();
    }

    public override AsynchronousFileChannel Truncate(long size)
    {
        @delegate.Truncate(size);
        return this;
    }

    public override void Force(bool metaData)
    {
        @delegate.Force(metaData);
    }

    public override void Lock<A>(long position, long size, bool shared, A attachment, CompletionHandler<FileLock, A> handler)
    {
        @delegate.Lock(position, size, shared, attachment, handler);
    }

    public override Future<FileLock> Lock(long position, long size, bool shared)
    {
        return @delegate.Lock(position, size, shared);
    }

    public override FileLock TryLock(long position, long size, bool shared)
    {
        return @delegate.TryLock(position, size, shared);
    }

    public override void Read<A>(Special.ByteBuffer dst, long position, A attachment, CompletionHandler<int, A> handler)
    {
        @delegate.Read(dst, position, attachment, handler);
    }

    public override Future<int> Read(Special.ByteBuffer dst, long position)
    {
        return @delegate.Read(dst, position);
    }

    public override void Write<A>(Special.ByteBuffer src, long position, A attachment, CompletionHandler<int, A> handler)
    {
        @delegate.Write(src, position, attachment, handler);
    }

    public override Future<int> Write(Special.ByteBuffer src, long position)
    {
        return @delegate.Write(src, position);
    }
}
