using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public abstract class BaseChunkedDirectoryTestCase : BaseDirectoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return GetDirectory(path, 1 << TestUtil.NextInt(Random(), 10, 20));
    }

    /// <summary>
    /// Creates a new directory with the specified max chunk size
    /// </summary>
    protected abstract Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path, int maxChunkSize);
    public virtual void TestGroupVIntMultiBlocks()
    {
        int maxChunkSize = Random().NextInt(64, 512);
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir(), maxChunkSize))
        {
            DoTestGroupVInt(dir, 10, 1, 31, 1024);
        }
    }

    public virtual void TestCloneClose()
    {
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testCloneClose"));
        Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
        long[] values = new long[]
        {
            0,
            7,
            11,
            9
        };
        io.WriteVInt(5);
        io.WriteGroupVInts(values, values.Length);
        io.Dispose();
        IndexInput one = dir.OpenInput("bytes", IOContext.DEFAULT);
        IndexInput two = one.Clone();
        // clone of clone
        IndexInput three = two.Clone();
        two.Dispose();
        AssertEquals(5, one.ReadVInt());
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            two.ReadVInt();
        }));
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            GroupVIntUtil.ReadGroupVInts(two, values, values.length);
        }));
        AssertEquals(5, three.ReadVInt());
        one.Dispose();
        three.Dispose();
        dir.Dispose();
    }

    public virtual void TestCloneSliceClose()
    {
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testCloneSliceClose"));
        Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
        long[] values = new long[]
        {
            0,
            7,
            11,
            9
        };
        io.WriteInt(1);
        io.WriteInt(2);
        // will write 5 bytes
        io.WriteGroupVInts(values, values.Length);
        io.Dispose();
        IndexInput slicer = dir.OpenInput("bytes", NewIOContext(Random()));
        IndexInput one = slicer.Slice("first int", 0, 4 + 5);
        IndexInput two = slicer.Slice("second int", 4, 4);
        one.Dispose();
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            one.ReadInt();
        }));
        ExpectThrows(typeof(ObjectDisposedException), (() =>
        {
            GroupVIntUtil.ReadGroupVInts(one, values, values.length);
        }));
        AssertEquals(2, two.ReadInt());
        // reopen a new slice "another":
        IndexInput another = slicer.Slice("first int", 0, 4);
        AssertEquals(1, another.ReadInt());
        another.Dispose();
        two.Dispose();
        slicer.Dispose();
        dir.Dispose();
    }

    public virtual void TestSeekZero()
    {
        int upto = TEST_NIGHTLY ? 31 : 3;
        for (int i = 0; i < upto; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekZero"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("zeroBytes", NewIOContext(Random()));
            io.Dispose();
            IndexInput ii = dir.OpenInput("zeroBytes", NewIOContext(Random()));
            ii.Seek(0L);
            ii.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSeekSliceZero()
    {
        int upto = TEST_NIGHTLY ? 31 : 3;
        for (int i = 0; i < upto; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekSliceZero"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("zeroBytes", NewIOContext(Random()));
            io.Dispose();
            IndexInput slicer = dir.OpenInput("zeroBytes", NewIOContext(Random()));
            IndexInput ii = slicer.Slice("zero-length slice", 0, 0);
            ii.Seek(0L);
            ii.Dispose();
            slicer.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSeekEnd()
    {
        for (int i = 0; i < 17; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekEnd"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
            byte[] bytes = new byte[1 << i];
            Random().NextBytes(bytes);
            io.WriteBytes(bytes, bytes.Length);
            io.Dispose();
            IndexInput ii = dir.OpenInput("bytes", NewIOContext(Random()));
            byte[] actual = new byte[1 << i];
            ii.ReadBytes(actual, 0, actual.Length);
            AssertEquals(new BytesRef(bytes), new BytesRef(actual));
            ii.Seek(1 << i);
            ii.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSeekSliceEnd()
    {
        for (int i = 0; i < 17; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekSliceEnd"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
            byte[] bytes = new byte[1 << i];
            Random().NextBytes(bytes);
            io.WriteBytes(bytes, bytes.Length);
            io.Dispose();
            IndexInput slicer = dir.OpenInput("bytes", NewIOContext(Random()));
            IndexInput ii = slicer.Slice("full slice", 0, bytes.Length);
            byte[] actual = new byte[1 << i];
            ii.ReadBytes(actual, 0, actual.Length);
            AssertEquals(new BytesRef(bytes), new BytesRef(actual));
            ii.Seek(1 << i);
            ii.Dispose();
            slicer.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSeeking()
    {
        int numIters = TEST_NIGHTLY ? 10 : 1;
        for (int i = 0; i < numIters; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeeking"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
            // make sure we switch buffers
            byte[] bytes = new byte[1 << (i + 1)];
            Random().NextBytes(bytes);
            io.WriteBytes(bytes, bytes.Length);
            io.Dispose();
            IndexInput ii = dir.OpenInput("bytes", NewIOContext(Random()));
            // first read all bytes
            byte[] actual = new byte[1 << (i + 1)];
            ii.ReadBytes(actual, 0, actual.Length);
            AssertEquals(new BytesRef(bytes), new BytesRef(actual));
            for (int sliceStart = 0; sliceStart < bytes.Length; sliceStart++)
            {
                for (int sliceLength = 0; sliceLength < bytes.Length - sliceStart; sliceLength++)
                {
                    byte[] slice = new byte[sliceLength];
                    ii.Seek(sliceStart);
                    ii.ReadBytes(slice, 0, slice.Length);
                    AssertEquals(new BytesRef(bytes, sliceStart, sliceLength), new BytesRef(slice));
                }
            }

            ii.Dispose();
            dir.Dispose();
        }
    }

    // note instead of seeking to offset and reading length, this opens slices at the
    // the various offset+length and just does readBytes.
    public virtual void TestSlicedSeeking()
    {
        int numIters = TEST_NIGHTLY ? 10 : 1;
        for (int i = 0; i < numIters; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSlicedSeeking"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
            // make sure we switch buffers
            byte[] bytes = new byte[1 << (i + 1)];
            Random().NextBytes(bytes);
            io.WriteBytes(bytes, bytes.Length);
            io.Dispose();
            IndexInput ii = dir.OpenInput("bytes", NewIOContext(Random()));
            // first read all bytes
            byte[] actual = new byte[1 << (i + 1)];
            ii.ReadBytes(actual, 0, actual.Length);
            ii.Dispose();
            AssertEquals(new BytesRef(bytes), new BytesRef(actual));
            IndexInput slicer = dir.OpenInput("bytes", NewIOContext(Random()));
            for (int sliceStart = 0; sliceStart < bytes.Length; sliceStart++)
            {
                for (int sliceLength = 0; sliceLength < bytes.Length - sliceStart; sliceLength++)
                {
                    AssertSlice(bytes, slicer, 0, sliceStart, sliceLength);
                }
            }

            slicer.Dispose();
            dir.Dispose();
        }
    }

    public override void TestSliceOfSlice()
    {
        int upto = TEST_NIGHTLY ? 10 : 8;
        for (int i = 0; i < upto; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSliceOfSlice"), 1 << i);
            Org.Apache.Lucene.Store.IndexOutput io = dir.CreateOutput("bytes", NewIOContext(Random()));
            // make sure we switch buffers
            byte[] bytes = new byte[1 << (i + 1)];
            Random().NextBytes(bytes);
            io.WriteBytes(bytes, bytes.Length);
            io.Dispose();
            IndexInput ii = dir.OpenInput("bytes", NewIOContext(Random()));
            // first read all bytes
            byte[] actual = new byte[1 << (i + 1)];
            ii.ReadBytes(actual, 0, actual.Length);
            ii.Dispose();
            AssertEquals(new BytesRef(bytes), new BytesRef(actual));
            IndexInput outerSlicer = dir.OpenInput("bytes", NewIOContext(Random()));
            int outerSliceStart = Random().NextInt(bytes.Length / 2);
            int outerSliceLength = Random().NextInt(bytes.Length - outerSliceStart);
            IndexInput innerSlicer = outerSlicer.Slice("parentBytesSlice", outerSliceStart, outerSliceLength);
            for (int sliceStart = 0; sliceStart < outerSliceLength; sliceStart++)
            {
                for (int sliceLength = 0; sliceLength < outerSliceLength - sliceStart; sliceLength++)
                {
                    AssertSlice(bytes, innerSlicer, outerSliceStart, sliceStart, sliceLength);
                }
            }

            innerSlicer.Dispose();
            outerSlicer.Dispose();
            dir.Dispose();
        }
    }

    private void AssertSlice(byte[] bytes, IndexInput slicer, int outerSliceStart, int sliceStart, int sliceLength)
    {
        byte[] slice = new byte[sliceLength];
        IndexInput input = slicer.Slice("bytesSlice", sliceStart, slice.Length);
        input.ReadBytes(slice, 0, slice.Length);
        input.Dispose();
        AssertEquals(new BytesRef(bytes, outerSliceStart + sliceStart, sliceLength), new BytesRef(slice));
    }

    public virtual void TestRandomChunkSizes()
    {
        int num = TEST_NIGHTLY ? AtLeast(10) : 3;
        for (int i = 0; i < num; i++)
        {
            AssertChunking(Random(), TestUtil.NextInt(Random(), 20, 100));
        }
    }

    private void AssertChunking(Random random, int chunkSize)
    {
        System.IO.DirectoryInfo path = CreateTempDir("mmap" + chunkSize);
        Org.Apache.Lucene.Store.Directory chunkedDir = GetDirectory(path, chunkSize);
        MockDirectoryWrapper dir = new MockDirectoryWrapper(random, chunkedDir);
        RandomIndexWriter writer = new RandomIndexWriter(random, dir, NewIndexWriterConfig(new MockAnalyzer(random)).SetMergePolicy(NewLogMergePolicy()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field docid = NewStringField("docid", "0", Field.Store.YES);
        Org.Apache.Lucene.Document.Field junk = NewStringField("junk", "", Field.Store.YES);
        doc.Add(docid);
        doc.Add(junk);
        int numDocs = 100;
        for (int i = 0; i < numDocs; i++)
        {
            docid.SetStringValue("" + i);
            junk.SetStringValue(TestUtil.RandomUnicodeString(random));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        StoredFields storedFields = reader.StoredFields();
        int numAsserts = AtLeast(100);
        for (int i = 0; i < numAsserts; i++)
        {
            int docID = random.NextInt(numDocs);
            AssertEquals("" + docID, storedFields.Document(docID)["docid"]);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestBytesCrossBoundary()
    {
        int num = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 100, 1000) : TestUtil.NextInt(Random(), 50, 100);
        byte[] bytes = new byte[num];
        Random().NextBytes(bytes);
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testBytesCrossBoundary"), 16))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("bytesCrossBoundary", NewIOContext(Random())))
            {
                @out.WriteBytes(bytes, bytes.Length);
            }

            using (IndexInput input = dir.OpenInput("bytesCrossBoundary", NewIOContext(Random())))
            {
                RandomAccessInput slice = input.RandomAccessSlice(0, input.Length());
                AssertEquals(input.Length(), slice.Length());
                AssertBytes(slice, bytes, 0);
                // subslices
                for (int offset = 1; offset < bytes.Length; offset++)
                {
                    RandomAccessInput subslice = input.RandomAccessSlice(offset, input.Length() - offset);
                    AssertEquals(input.Length() - offset, subslice.Length());
                    AssertBytes(subslice, bytes, offset);
                }

                // with padding
                for (int i = 1; i < 7; i++)
                {
                    string name = "bytes-" + i;
                    Org.Apache.Lucene.Store.IndexOutput o = dir.CreateOutput(name, NewIOContext(Random()));
                    byte[] junk = new byte[i];
                    Random().NextBytes(junk);
                    o.WriteBytes(junk, junk.Length);
                    input.Seek(0);
                    o.CopyBytes(input, input.Length());
                    o.Dispose();
                    IndexInput padded = dir.OpenInput(name, NewIOContext(Random()));
                    RandomAccessInput whole = padded.RandomAccessSlice(i, padded.Length() - i);
                    AssertEquals(padded.Length() - i, whole.Length());
                    AssertBytes(whole, bytes, 0);
                    padded.Dispose();
                }
            }
        }
    }

    public virtual void TestLittleEndianLongsCrossBoundary()
    {
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testLittleEndianLongsCrossBoundary"), 16))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("littleEndianLongs", NewIOContext(Random())))
            {
                @out.WriteByte((byte)(2));
                @out.WriteLong(3L);
                @out.WriteLong(long.MaxValue);
                @out.WriteLong(-3L);
            }

            using (IndexInput input = dir.OpenInput("littleEndianLongs", NewIOContext(Random())))
            {
                AssertEquals(25, input.Length());
                AssertEquals(2, input.ReadByte());
                long[] l = new long[4];
                input.ReadLongs(l, 1, 3);
                AssertArrayEquals(new long[] { 0L, 3L, long.MaxValue, -3L }, l);
                AssertEquals(25, input.GetFilePointer());
            }
        }
    }

    public virtual void TestLittleEndianFloatsCrossBoundary()
    {
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testFloatsCrossBoundary"), 8))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("Floats", NewIOContext(Random())))
            {
                @out.WriteByte((byte)(2));
                @out.WriteInt(Float.FloatToIntBits(3F));
                @out.WriteInt(Float.FloatToIntBits(float.MaxValue));
                @out.WriteInt(Float.FloatToIntBits(-3F));
            }

            using (IndexInput input = dir.OpenInput("Floats", NewIOContext(Random())))
            {
                AssertEquals(13, input.Length());
                AssertEquals(2, input.ReadByte());
                float[] ff = new float[4];
                input.ReadFloats(ff, 1, 3);
                AssertArrayEquals(new float[] { 0, 3F, float.MaxValue, -3F }, ff, 0);
                AssertEquals(13, input.GetFilePointer());
            }
        }
    }
}