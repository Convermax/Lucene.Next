using Lucene.Store;
using Lucene.Tests.Store;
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

namespace Lucene.Misc.Store;
public class TestByteWritesTrackingDirectoryWrapper : BaseDirectoryTestCase
{
    public virtual void TestEmptyDir()
    {
        ByteWritesTrackingDirectoryWrapper dir = new ByteWritesTrackingDirectoryWrapper(new ByteBuffersDirectory());
        AssertEquals(0, dir.GetFlushedBytes());
        AssertEquals(0, dir.GetMergedBytes());
    }

    public virtual void TestRandomOutput()
    {
        ByteWritesTrackingDirectoryWrapper dir = new ByteWritesTrackingDirectoryWrapper(new ByteBuffersDirectory());
        int expectedFlushBytes = Random().NextInt(100);
        int expectedMergeBytes = Random().NextInt(100);
        Lucene.Store.IndexOutput output = dir.CreateOutput("write", new Lucene.Store.IOContext(new FlushInfo(10, expectedFlushBytes)));
        byte[] flushBytesArr = new byte[expectedFlushBytes];
        for (int i = 0; i < expectedFlushBytes; i++)
        {
            flushBytesArr[i] = (byte)(Random().NextInt(127));
        }

        output.WriteBytes(flushBytesArr, flushBytesArr.Length);
        AssertEquals(0, dir.GetFlushedBytes());
        AssertEquals(0, dir.GetMergedBytes());
        output.Dispose();
        // now merge bytes
        output = dir.CreateOutput("merge", new Lucene.Store.IOContext(new MergeInfo(10, expectedMergeBytes, false, 2)));
        byte[] mergeBytesArr = new byte[expectedMergeBytes];
        for (int i = 0; i < expectedMergeBytes; i++)
        {
            mergeBytesArr[i] = (byte)(Random().NextInt(127));
        }

        output.WriteBytes(mergeBytesArr, mergeBytesArr.Length);
        AssertEquals(expectedFlushBytes, dir.GetFlushedBytes());
        AssertEquals(0, dir.GetMergedBytes());
        output.Dispose();
        AssertEquals(expectedFlushBytes, dir.GetFlushedBytes());
        AssertEquals(expectedMergeBytes, dir.GetMergedBytes());
    }

    public virtual void TestRandomTempOutput()
    {
        ByteWritesTrackingDirectoryWrapper dir = new ByteWritesTrackingDirectoryWrapper(new ByteBuffersDirectory(), true);
        int expectedFlushBytes = Random().NextInt(100);
        int expectedMergeBytes = Random().NextInt(100);
        Lucene.Store.IndexOutput output = dir.CreateTempOutput("temp", "write", new Lucene.Store.IOContext(new FlushInfo(10, expectedFlushBytes)));
        byte[] flushBytesArr = new byte[expectedFlushBytes];
        for (int i = 0; i < expectedFlushBytes; i++)
        {
            flushBytesArr[i] = (byte)(Random().NextInt(127));
        }

        output.WriteBytes(flushBytesArr, flushBytesArr.Length);
        AssertEquals(0, dir.GetFlushedBytes());
        AssertEquals(0, dir.GetMergedBytes());
        output.Dispose();
        // now merge bytes
        output = dir.CreateTempOutput("temp", "merge", new Lucene.Store.IOContext(new MergeInfo(10, expectedMergeBytes, false, 2)));
        byte[] mergeBytesArr = new byte[expectedMergeBytes];
        for (int i = 0; i < expectedMergeBytes; i++)
        {
            mergeBytesArr[i] = (byte)(Random().NextInt(127));
        }

        output.WriteBytes(mergeBytesArr, mergeBytesArr.Length);
        AssertEquals(expectedFlushBytes, dir.GetFlushedBytes());
        AssertEquals(0, dir.GetMergedBytes());
        output.Dispose();
        AssertEquals(expectedFlushBytes, dir.GetFlushedBytes());
        AssertEquals(expectedMergeBytes, dir.GetMergedBytes());
    }

    protected override Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return new ByteWritesTrackingDirectoryWrapper(new ByteBuffersDirectory());
    }
}