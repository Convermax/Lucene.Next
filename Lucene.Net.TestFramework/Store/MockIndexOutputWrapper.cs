using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Store;
public class MockIndexOutputWrapper : FilterIndexOutput
{
    private MockDirectoryWrapper dir;
    private bool first = true;
    internal readonly string name;
    internal byte[] singleByte = new byte[1];
    /// <summary>
    /// Construct an empty output buffer.
    /// </summary>
    public MockIndexOutputWrapper(MockDirectoryWrapper dir, Org.Apache.Lucene.Store.IndexOutput @out, string name) : base("MockIndexOutputWrapper(" + @out + ")", @out.GetName(), @out)
    {
        this.dir = dir;
        this.name = name;
    }

    private void CheckCrashed()
    {
        // If crashed since we were opened, then don't write anything
        if (dir.crashed)
        {
            throw new System.IO.IOException(dir.GetType().GetSimpleName() + " has crashed; cannot write to " + name);
        }
    }

    private void CheckDiskFull(byte[] b, int offset, Org.Apache.Lucene.Store.DataInput @in, long len)
    {
        long freeSpace = dir.maxSize == 0 ? 0 : dir.maxSize - dir.SizeInBytes();
        long realUsage = 0;
        // Enforce disk full:
        if (dir.maxSize != 0 && freeSpace <= len)
        {
            // Compute the real disk free.  This will greatly slow
            // down our test but makes it more accurate:
            realUsage = dir.SizeInBytes();
            freeSpace = dir.maxSize - realUsage;
        }

        if (dir.maxSize != 0 && freeSpace <= len)
        {
            if (freeSpace > 0)
            {
                realUsage += freeSpace;
                if (b != null)
                {
                    @out.WriteBytes(b, offset, (int)(freeSpace));
                }
                else
                {
                    @out.CopyBytes(@in, (int)(freeSpace));
                }
            }

            if (realUsage > dir.maxUsedSize)
            {
                dir.maxUsedSize = realUsage;
            }

            string message = "fake disk full at " + dir.SizeInBytes() + " bytes when writing " + name + " (file length=" + @out.GetFilePointer();
            if (freeSpace > 0)
            {
                message += "; wrote " + freeSpace + " of " + len + " bytes";
            }

            message += ")";
            if (LuceneTestCase.VERBOSE)
            {
                System.@out.Println(Thread.CurrentThread().GetName() + ": MDW: now throw fake disk full");
                new Exception().PrintStackTrace(System.@out);
            }

            throw new System.IO.IOException(message);
        }
    }

    private bool closed;
    public override void Dispose()
    {
        if (closed)
        {
            // don't mask double-close bugs
            @out.Dispose();
            return;
        }

        closed = true;
        try
        {
            using (IDisposable @out = this.@out)
            {
                if (!(@out != null))
                    Debug.Fail("@out!=null");
                dir.MaybeThrowDeterministicException();
            }
        }
        finally
        {
            dir.RemoveIndexOutput(this, name);
            if (dir.trackDiskUsage)
            {
                // Now compute actual disk usage & track the maxUsedSize
                // in the MockDirectoryWrapper:
                long size = dir.SizeInBytes();
                if (size > dir.maxUsedSize)
                {
                    dir.maxUsedSize = size;
                }
            }
        }
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("Already closed: " + this);
        }
    }

    public override void WriteByte(byte b)
    {
        singleByte[0] = b;
        WriteBytes(singleByte, 0, 1);
    }

    public override void WriteBytes(byte[] b, int offset, int len)
    {
        EnsureOpen();
        CheckCrashed();
        CheckDiskFull(b, offset, null, len);
        if (dir.randomState.NextInt(200) == 0)
        {
            int half = len / 2;
            @out.WriteBytes(b, offset, half);
            Thread.Yield();
            @out.WriteBytes(b, offset + half, len - half);
        }
        else
        {
            @out.WriteBytes(b, offset, len);
        }

        dir.MaybeThrowDeterministicException();
        if (first)
        {
            // Maybe throw random exception; only do this on first
            // write to a new file:
            first = false;
            dir.MaybeThrowIOException(name);
        }
    }

    public override void WriteBytes(byte[] b, int len)
    {
        WriteBytes(b, 0, len);
    }

    public override void CopyBytes(Org.Apache.Lucene.Store.DataInput input, long numBytes)
    {
        EnsureOpen();
        CheckCrashed();
        CheckDiskFull(null, 0, input, numBytes);
        @out.CopyBytes(input, numBytes);
        dir.MaybeThrowDeterministicException();
    }
}