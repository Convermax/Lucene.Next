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
public abstract class FilterFileChannel : FileChannel
{
    /// <summary>
    /// The underlying {@code FileChannel} instance.
    /// </summary>
    protected readonly FileChannel @delegate;
    /// <summary>
    /// Construct a {@code FilterFileChannel} based on the specified base channel.
    /// 
    /// <p>Note that base channel is closed if this channel is closed.
    /// </summary>
    /// <param name = "delegate">specified base channel.</param>
    public FilterFileChannel(FileChannel @delegate)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    public override int Read(Special.ByteBuffer dst)
    {
        return @delegate.Read(dst);
    }

    public override long Read(Special.ByteBuffer[] dsts, int offset, int length)
    {
        return @delegate.Read(dsts, offset, length);
    }

    public override int Write(Special.ByteBuffer src)
    {
        return @delegate.Write(src);
    }

    public override long Write(Special.ByteBuffer[] srcs, int offset, int length)
    {
        return @delegate.Write(srcs, offset, length);
    }

    public override long Position()
    {
        return @delegate.Position();
    }

    public override FileChannel Position(long newPosition)
    {
        @delegate.Position(newPosition);
        return this;
    }

    public override long Count()
    {
        return @delegate.Count();
    }

    public override FileChannel Truncate(long size)
    {
        @delegate.Truncate(size);
        return this;
    }

    public override void Force(bool metaData)
    {
        @delegate.Force(metaData);
    }

    public override long TransferTo(long position, long count, WritableByteChannel target)
    {
        return @delegate.TransferTo(position, count, target);
    }

    public override long TransferFrom(ReadableByteChannel src, long position, long count)
    {
        return @delegate.TransferFrom(src, position, count);
    }

    public override int Read(Special.ByteBuffer dst, long position)
    {
        return @delegate.Read(dst, position);
    }

    public override int Write(Special.ByteBuffer src, long position)
    {
        return @delegate.Write(src, position);
    }

    public override MappedByteBuffer Map(MapMode mode, long position, long size)
    {
        return @delegate.Map(mode, position, size);
    }

    public override MemorySegment Map(MapMode mode, long offset, long size, Arena arena)
    {
        return @delegate.Map(mode, offset, size, arena);
    }

    public override FileLock Lock(long position, long size, bool shared)
    {
        return @delegate.Lock(position, size, shared);
    }

    public override FileLock TryLock(long position, long size, bool shared)
    {
        return @delegate.TryLock(position, size, shared);
    }

    protected override void ImplCloseChannel()
    {
        // we can't call implCloseChannel, but calling this instead is "ok":
        // http://mail.openjdk.java.net/pipermail/nio-dev/2015-September/003322.html
        @delegate.Dispose();
    }
}
