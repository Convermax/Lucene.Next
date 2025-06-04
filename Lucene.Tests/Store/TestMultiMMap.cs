using Lucene.Tests.Store;
using Lucene.Util;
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

namespace Lucene.Store;
public class TestMultiMMap : BaseChunkedDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path, int maxChunkSize)
    {
        return new MMapDirectory(path, maxChunkSize);
    }

    public virtual void TestSeekingExceptions()
    {
        int sliceSize = 128;
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir(), sliceSize))
        {
            int size = 128 + 63;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("a", IOContext.DEFAULT))
            {
                for (int i = 0; i < size; ++i)
                {
                    @out.WriteByte((byte)(0));
                }
            }

            using (IndexInput @in = dir.OpenInput("a", IOContext.DEFAULT))
            {
                long negativePos = -1234;
                var e = ExpectThrowsAnyOf<Exception>(ListUtils.Of(typeof(ArgumentException), typeof(InvalidOperationException)), (() => @in.Seek(negativePos)));
                AssertTrue("does not mention negative position", e.GetMessage().Contains("negative position"));
                long posAfterEOF = size + 123;
                var eof = ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => @in.Seek(posAfterEOF)));
                AssertTrue("wrong position in error message: " + eof, eof.GetMessage().Contains(String.Format(Locale.ROOT, "(pos={0})", posAfterEOF)));
                // this test verifies that the invalid position is transformed back to original one for
                // exception by slicing:
                IndexInput slice = @in.Slice("slice", 33, sliceSize + 15);
                // ensure that the slice uses multi-mmap:
                AssertCorrectImpl(false, slice);
                eof = ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => slice.Seek(posAfterEOF)));
                AssertTrue("wrong position in error message: " + eof, eof.GetMessage().Contains(String.Format(Locale.ROOT, "(pos={0})", posAfterEOF)));
            }
        }
    }

    public virtual void TestCloneSafety()
    {
        Lucene.Store.Directory mmapDir = GetDirectory(CreateTempDir("testCloneSafety"));
        Lucene.Store.IndexOutput io = mmapDir.CreateOutput("bytes", NewIOContext(Random()));
        io.WriteVInt(5);
        io.Dispose();
        IndexInput one = mmapDir.OpenInput("bytes", IOContext.DEFAULT);
        IndexInput two = one.Clone();
        // clone of clone
        IndexInput three = two.Clone();
        one.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            one.ReadVInt();
        }));
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            two.ReadVInt();
        }));
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            three.ReadVInt();
        }));
        two.Dispose();
        three.Dispose();
        // test double close of master:
        one.Dispose();
        mmapDir.Dispose();
    }

    public virtual void TestCloneSliceSafety()
    {
        Lucene.Store.Directory mmapDir = GetDirectory(CreateTempDir("testCloneSliceSafety"));
        Lucene.Store.IndexOutput io = mmapDir.CreateOutput("bytes", NewIOContext(Random()));
        io.WriteInt(1);
        io.WriteInt(2);
        io.Dispose();
        IndexInput slicer = mmapDir.OpenInput("bytes", NewIOContext(Random()));
        IndexInput one = slicer.Slice("first int", 0, 4);
        IndexInput two = slicer.Slice("second int", 4, 4);
        // clone of clone
        IndexInput three = one.Clone();
        // clone of clone
        IndexInput four = two.Clone();
        slicer.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            one.ReadInt();
        }));
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            two.ReadInt();
        }));
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            three.ReadInt();
        }));
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            four.ReadInt();
        }));
        one.Dispose();
        two.Dispose();
        three.Dispose();
        four.Dispose();
        // test double-close of slicer:
        slicer.Dispose();
        mmapDir.Dispose();
    }

    // test has asserts specific to mmap impl...
    public virtual void TestImplementations()
    {
        for (int i = 2; i < 12; i++)
        {
            int chunkSize = 1 << i;
            Lucene.Store.Directory mmapDir = GetDirectory(CreateTempDir("testImplementations"), chunkSize);
            Lucene.Store.IndexOutput io = mmapDir.CreateOutput("bytes", NewIOContext(Random()));
            // add some buffer of 3 for slice tests
            int size = Random().NextInt(chunkSize * 2) + 3;
            byte[] bytes = new byte[size];
            Random().NextBytes(bytes);
            io.WriteBytes(bytes, bytes.Length);
            io.Dispose();
            IndexInput ii = mmapDir.OpenInput("bytes", NewIOContext(Random()));
            // first read all bytes
            byte[] actual = new byte[size];
            ii.ReadBytes(actual, 0, actual.Length);
            AssertEquals(new BytesRef(bytes), new BytesRef(actual));
            // reinit:
            ii.Seek(0L);
            // check impl (we must check size < chunksize: currently, if size==chunkSize, we get 2
            // buffers, the second one empty:
            AssertCorrectImpl(size < chunkSize, ii);
            // clone tests:
            AssertSame(ii.GetType(), ii.Clone().GetType());
            // slice test (offset 0)
            int sliceSize = Random().NextInt(size);
            IndexInput slice = ii.Slice("slice", 0, sliceSize);
            AssertCorrectImpl(sliceSize < chunkSize, slice);
            // slice test (offset > 0 )
            int offset = Random().NextInt(size - 1) + 1;
            sliceSize = Random().NextInt(size - offset + 1);
            slice = ii.Slice("slice", offset, sliceSize);
            // System.out.println(offset + "/" + sliceSize + " chunkSize=" + chunkSize + " " +
            // slice.getClass());
            AssertCorrectImpl(offset % chunkSize + sliceSize < chunkSize, slice);
            ii.Dispose();
            mmapDir.Dispose();
        }
    }

    private static void AssertCorrectImpl(bool isSingle, IndexInput ii)
    {
        var clazz = ii.GetType();
        if (isSingle)
        {
            AssertTrue("Require a single impl, got " + clazz, clazz.GetSimpleName().Matches("Single\\w+Impl"));
        }
        else
        {
            AssertTrue("Require a multi impl, got " + clazz, clazz.GetSimpleName().Matches("Multi\\w+Impl"));
        }
    }
}