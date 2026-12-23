using Lucene.Internal.Tests;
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

namespace Lucene.Tests.Store;
public class MockIndexInputWrapper : FilterIndexInput
{
    static MockIndexInputWrapper()
    {
        TestSecrets.GetFilterInputIndexAccess()(typeof(MockIndexInputWrapper));
    }

    private MockDirectoryWrapper dir;
    internal readonly string name;
    private volatile bool closed;
    // Which MockIndexInputWrapper we were cloned from, or null if we are not a clone:
    private readonly MockIndexInputWrapper parent;
    private readonly bool confined;
    private readonly ThreadWrapper thread;
    /// <summary>
    /// Sole constructor
    /// </summary>
    public MockIndexInputWrapper(MockDirectoryWrapper dir, string name, IndexInput @delegate, MockIndexInputWrapper parent, bool confined) : base("MockIndexInputWrapper(name=" + name + " delegate=" + @delegate + ")", @delegate)
    {
        // If we are a clone then our parent better not be a clone!
        if (Asserts.Enabled && !(parent == null || parent.parent == null))
            throw new InvalidOperationException("parent==null||parent.parent==null");
        this.parent = parent;
        this.name = name;
        this.dir = dir;
        this.confined = confined;
        this.thread = Thread.CurrentThread;
    }

    public override void Dispose()
    {
        if (closed)
        {
            // don't mask double-close bugs
            @in.Dispose();
            return;
        }

        closed = true;
        using (IDisposable @delegate = @in)
        {
            // Pending resolution on LUCENE-686 we may want to
            // remove the conditional check so we also track that
            // all clones get closed:
            if (Asserts.Enabled && !(@delegate != null))
                throw new InvalidOperationException("@delegate!=null");
            if (parent == null)
            {
                dir.RemoveIndexInput(this, name);
            }

            dir.MaybeThrowDeterministicException();
        }
    }

    private void EnsureOpen()
    {
        // TODO: not great this is a volatile read (closed) ... we should deploy heavy JVM voodoo like
        // SwitchPoint to avoid this
        if (closed)
        {
            throw new Exception("Abusing closed IndexInput!");
        }

        if (parent != null && parent.closed)
        {
            throw new Exception("Abusing clone of a closed IndexInput!");
        }
    }

    private void EnsureAccessible()
    {
        if (confined && thread != Thread.CurrentThread)
        {
            throw new Exception("Abusing from another thread!");
        }
    }

    public override MockIndexInputWrapper Clone()
    {
        EnsureOpen();
        if (dir.verboseClone)
        {
            new Exception("clone: " + this).PrintStackTrace(DummySystem.@out);
        }

        dir.inputCloneCount.IncrementAndGet();
        IndexInput iiclone = @in.Clone();
        MockIndexInputWrapper clone = new MockIndexInputWrapper(dir, name, iiclone, parent != null ? parent : this, confined);
        // Pending resolution on LUCENE-686 we may want to
        // uncomment this code so that we also track that all
        // clones get closed:
        /*
         synchronized(dir.openFiles) {
         if (dir.openFiles.containsKey(name)) {
         Integer v = (Integer) dir.openFiles.get(name);
         v = Integer.valueOf(v.intValue()+1);
         dir.openFiles.put(name, v);
         } else {
         throw new RuntimeException("BUG: cloned file was not open?");
         }
         }
         */
        return clone;
    }

    public override IndexInput Slice(string sliceDescription, long offset, long length)
    {
        EnsureOpen();
        if (dir.verboseClone)
        {
            new Exception("slice: " + this).PrintStackTrace(DummySystem.@out);
        }

        dir.inputCloneCount.IncrementAndGet();
        IndexInput slice = @in.Slice(sliceDescription, offset, length);
        MockIndexInputWrapper clone = new MockIndexInputWrapper(dir, sliceDescription, slice, parent != null ? parent : this, confined);
        return clone;
    }

    public override IndexInput Slice(string sliceDescription, long offset, long length, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        if (dir.verboseClone)
        {
            new Exception("slice: " + this).PrintStackTrace(DummySystem.@out);
        }

        dir.inputCloneCount.IncrementAndGet();
        IndexInput slice = @in.Slice(sliceDescription, offset, length);
        MockIndexInputWrapper clone = new MockIndexInputWrapper(dir, sliceDescription, slice, parent != null ? parent : this, confined);
        return clone;
    }

    public override long GetFilePointer()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.GetFilePointer();
    }

    public override void Seek(long pos)
    {
        EnsureOpen();
        EnsureAccessible();
        @in.Seek(pos);
    }

    public override bool Prefetch(long offset, long length)
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.Prefetch(offset, length);
    }

    public override Optional<bool> IsLoaded()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.IsLoaded();
    }

    public override void UpdateIOContext(Lucene.Store.IOContext context)
    {
        EnsureOpen();
        EnsureAccessible();
        @in.UpdateIOContext(context);
    }

    public override bool IsEfficientFor(Lucene.Store.IOContext context)
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.IsEfficientFor(context);
    }

    public override long Length()
    {
        EnsureOpen();
        return @in.Length();
    }

    public override byte ReadByte()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadByte();
    }

    public override void ReadBytes(byte[] b, int offset, int len)
    {
        EnsureOpen();
        EnsureAccessible();
        @in.ReadBytes(b, offset, len);
    }

    public override void ReadBytes(byte[] b, int offset, int len, bool useBuffer)
    {
        EnsureOpen();
        EnsureAccessible();
        @in.ReadBytes(b, offset, len, useBuffer);
    }

    public override void ReadFloats(float[] floats, int offset, int len)
    {
        EnsureOpen();
        EnsureAccessible();
        @in.ReadFloats(floats, offset, len);
    }

    public override short ReadShort()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadShort();
    }

    public override int ReadInt()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadInt();
    }

    public override long ReadLong()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadLong();
    }

    public override string ReadString()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadString();
    }

    public override int ReadVInt()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadVInt();
    }

    public override long ReadVLong()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadVLong();
    }

    public override int ReadZInt()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadZInt();
    }

    public override long ReadZLong()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadZLong();
    }

    public override void SkipBytes(long numBytes)
    {
        EnsureOpen();
        EnsureAccessible();
        base.SkipBytes(numBytes);
    }

    public override IDictionary<string, string> ReadMapOfStrings()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadMapOfStrings();
    }

    public override ISet<string> ReadSetOfStrings()
    {
        EnsureOpen();
        EnsureAccessible();
        return @in.ReadSetOfStrings();
    }

    public override string ToString()
    {
        return "MockIndexInputWrapper(" + @in + ")";
    }
}