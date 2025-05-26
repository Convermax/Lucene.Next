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

namespace Org.Apache.Lucene.Store;
public sealed class ByteBuffersIndexOutput : Org.Apache.Lucene.Store.IndexOutput
{
    private readonly Action<ByteBuffersDataOutput> onClose;
    private readonly Checksum checksum;
    private long lastChecksumPosition;
    private long lastChecksum;
    private ByteBuffersDataOutput @delegate;
    public ByteBuffersIndexOutput(ByteBuffersDataOutput @delegate, string resourceDescription, string name) : this(@delegate, resourceDescription, name, new CRC32(), null)
    {
    }

    public ByteBuffersIndexOutput(ByteBuffersDataOutput @delegate, string resourceDescription, string name, Checksum checksum, Action<ByteBuffersDataOutput> onClose) : base(resourceDescription, name)
    {
        this.@delegate = @delegate;
        this.checksum = checksum;
        this.onClose = onClose;
    }

    public override void Dispose()
    {
        // No special effort to be thread-safe here since IndexOutputs are not required to be
        // thread-safe.
        ByteBuffersDataOutput local = @delegate;
        @delegate = null;
        if (local != null && onClose != null)
        {
            onClose.Accept(local);
        }
    }

    public override long GetFilePointer()
    {
        EnsureOpen();
        return @delegate.Count();
    }

    public override long GetChecksum()
    {
        EnsureOpen();
        if (checksum == null)
        {
            throw new System.IO.IOException("This index output has no checksum computing ability: " + ToString());
        }

        // Compute checksum on the current content of the delegate.
        //
        // This way we can override more methods and pass them directly to the delegate for efficiency
        // of writing,
        // while allowing the checksum to be correctly computed on the current content of the output
        // buffer (IndexOutput
        // is per-thread, so no concurrent changes).
        if (lastChecksumPosition != @delegate.Count())
        {
            lastChecksumPosition = @delegate.Count();
            checksum.Reset();
            foreach (ByteBuffer bb in @delegate.ToBufferList())
            {
                checksum.Update(bb);
            }

            lastChecksum = checksum.GetValue();
        }

        return lastChecksum;
    }

    public override void WriteByte(byte b)
    {
        EnsureOpen();
        @delegate.WriteByte(b);
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        EnsureOpen();
        @delegate.WriteBytes(b, offset, length);
    }

    public override void WriteBytes(byte[] b, int length)
    {
        EnsureOpen();
        @delegate.WriteBytes(b, length);
    }

    public override void WriteInt(int i)
    {
        EnsureOpen();
        @delegate.WriteInt(i);
    }

    public override void WriteShort(short i)
    {
        EnsureOpen();
        @delegate.WriteShort(i);
    }

    public override void WriteLong(long i)
    {
        EnsureOpen();
        @delegate.WriteLong(i);
    }

    public override void WriteString(string s)
    {
        EnsureOpen();
        @delegate.WriteString(s);
    }

    public override void CopyBytes(Org.Apache.Lucene.Store.DataInput input, long numBytes)
    {
        EnsureOpen();
        @delegate.CopyBytes(input, numBytes);
    }

    public override void WriteMapOfStrings(Dictionary<string, string> map)
    {
        EnsureOpen();
        @delegate.WriteMapOfStrings(map);
    }

    public override void WriteSetOfStrings(HashSet<string> set)
    {
        EnsureOpen();
        @delegate.WriteSetOfStrings(set);
    }

    private void EnsureOpen()
    {
        if (@delegate == null)
        {
            throw new ObjectDisposedException("Already closed.");
        }
    }

    public byte[] ToArrayCopy()
    {
        return @delegate.ToArrayCopy();
    }
}
