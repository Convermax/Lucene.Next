using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Util.OfflineSorter;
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

namespace Lucene.Util;
public class TestOfflineSorter : LuceneTestCase
{
    private System.IO.FileSystemInfo tempDir;
    public override void SetUp()
    {
        base.SetUp();
        tempDir = CreateTempDir("mergesort");
    }

    public override void Dispose()
    {
        if (tempDir != null)
        {
            IOUtils.Rm(tempDir);
        }

        base.Dispose();
    }

    public virtual void TestEmpty()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            CheckSort(dir, new OfflineSorter(dir, "foo"), new byte[][] { });
        }
    }

    public virtual void TestSingleLine()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            CheckSort(dir, new OfflineSorter(dir, "foo"), new byte[][] { "Single line only.".GetBytes(Encoding.UTF8) });
        }
    }

    private ExecutorService RandomExecutorServiceOrNull()
    {
        if (Random().NextBoolean())
        {
            return null;
        }
        else
        {
            int maxThreads = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 2, 6) : 2;
            return new ThreadPoolExecutor(1, maxThreads, long.MaxValue, TimeUnit.MILLISECONDS, new LinkedBlockingQueue(), new NamedThreadFactory("TestOfflineSorter"));
        }
    }

    public virtual void TestIntermediateMerges()
    {
        // Sort 20 mb worth of data with 1mb buffer, binary merging.
        using (Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir()))
        {
            ExecutorService exec = RandomExecutorServiceOrNull();
            Lucene.Util.OfflineSorter.SortInfo info = CheckSort(dir, new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(1), 2, -1, exec, TestUtil.NextInt(Random(), 1, 4)), GenerateRandom((int)(OfflineSorter.MB) * 20));
            if (exec != null)
            {
                exec.ShutdownNow();
            }

            AssertTrue(info.mergeRounds > 10);
        }
    }

    public virtual void TestSmallRandom()
    {
        // Sort 10 mb worth of data with 512kb buffer.
        using (Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir()))
        {
            ExecutorService exec = RandomExecutorServiceOrNull();
            Lucene.Util.OfflineSorter.SortInfo sortInfo = CheckSort(dir, new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Kilobytes(512), OfflineSorter.MAX_TEMPFILES, -1, exec, TestUtil.NextInt(Random(), 1, 4)), GenerateRandom((int)(OfflineSorter.MB) * 10));
            if (exec != null)
            {
                exec.ShutdownNow();
            }

            AssertEquals(3, sortInfo.mergeRounds);
        }
    }

    [Nightly]
    public virtual void TestLargerRandom()
    {
        // Sort 100MB worth of data with 15mb buffer.
        using (Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir()))
        {
            ExecutorService exec = RandomExecutorServiceOrNull();
            CheckSort(dir, new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(16), OfflineSorter.MAX_TEMPFILES, -1, exec, TestUtil.NextInt(Random(), 1, 4)), GenerateRandom((int)(OfflineSorter.MB) * 100));
            if (exec != null)
            {
                exec.ShutdownNow();
            }
        }
    }

    private byte[][] GenerateRandom(int howMuchDataInBytes)
    {
        List<byte[]> data = new List<byte[]>();
        while (howMuchDataInBytes > 0)
        {
            byte[] current = new byte[Random().NextInt(256)];
            Random().NextBytes(current);
            data.Add(current);
            howMuchDataInBytes -= current.Length;
        }

        byte[][] bytes = data.ToArray<byte[][]>();
        return bytes;
    }

    // Generates same data every time:
    private byte[][] GenerateFixed(int howMuchDataInBytes)
    {
        List<byte[]> data = new List<byte[]>();
        int length = 256;
        byte counter = 0;
        while (howMuchDataInBytes > 0)
        {
            byte[] current = new byte[length];
            for (int i = 0; i < current.Length; i++)
            {
                current[i] = counter;
                counter++;
            }

            data.Add(current);
            howMuchDataInBytes -= current.Length;
            length--;
            if (length <= 128)
            {
                length = 256;
            }
        }

        byte[][] bytes = data.ToArray<byte[][]>();
        return bytes;
    }

    internal static readonly IComparer<byte[]> unsignedByteOrderComparator = new AnonymousIComparer();
    private sealed class AnonymousIComparer : IComparer
    {
        public int Compare(byte[] left, byte[] right)
        {
            int max = Math.Min(left.Length, right.Length);
            for (int i = 0, j = 0; i < max; i++, j++)
            {
                int diff = (left[i] & 0xff) - (right[j] & 0xff);
                if (diff != 0)
                {
                    return diff;
                }
            }

            return left.Length - right.Length;
        }
    }

    /// <summary>
    /// Check sorting data on an instance of {@link OfflineSorter}.
    /// </summary>
    private Lucene.Util.OfflineSorter.SortInfo CheckSort(Lucene.Store.Directory dir, OfflineSorter sorter, byte[][] data)
    {
        Lucene.Store.IndexOutput unsorted = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
        WriteAll(unsorted, data);
        Lucene.Store.IndexOutput golden = dir.CreateTempOutput("golden", "tmp", IOContext.DEFAULT);
        DummyArrays.Sort(data, unsignedByteOrderComparator);
        WriteAll(golden, data);
        string sorted = sorter.Sort(unsorted.GetName());
        // System.out.println("Input size [MB]: " + unsorted.length() / (1024 * 1024));
        // System.out.println(sortInfo);
        AssertFilesIdentical(dir, golden.GetName(), sorted);
        return sorter.sortInfo;
    }

    /// <summary>
    /// Make sure two files are byte-byte identical.
    /// </summary>
    private void AssertFilesIdentical(Lucene.Store.Directory dir, string golden, string sorted)
    {
        long numBytes = dir.FileLength(golden);
        AssertEquals(numBytes, dir.FileLength(sorted));
        byte[] buf1 = new byte[64 * 1024];
        byte[] buf2 = new byte[64 * 1024];
        using (IndexInput in1 = dir.OpenInput(golden, IOContext.READONCE))
        using (IndexInput in2 = dir.OpenInput(sorted, IOContext.READONCE))
        {
            long left = numBytes;
            while (left > 0)
            {
                int chunk = (int)(Math.Min(buf1.Length, left));
                left -= chunk;
                in1.ReadBytes(buf1, 0, chunk);
                in2.ReadBytes(buf2, 0, chunk);
                for (int i = 0; i < chunk; i++)
                {
                    AssertEquals(buf1[i], buf2[i]);
                }
            }
        }
    }

    /// <summary>
    /// NOTE: closes the provided {@link IndexOutput}
    /// </summary>
    private void WriteAll(Lucene.Store.IndexOutput @out, byte[][] data)
    {
        using (ByteSequencesWriter w = new OfflineSorter.ByteSequencesWriter(@out))
        {
            foreach (byte[] datum in data)
            {
                w.Write(datum);
            }

            CodecUtil.WriteFooter(@out);
        }
    }

    public virtual void TestRamBuffer()
    {
        int numIters = AtLeast(10000);
        for (int i = 0; i < numIters; i++)
        {
            BufferSize.Megabytes(1 + Random().NextInt(2047));
        }

        BufferSize.Megabytes(2047);
        BufferSize.Megabytes(1);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BufferSize.Megabytes(2048);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BufferSize.Megabytes(0);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BufferSize.Megabytes(-1);
        }));
    }

    public virtual void TestThreadSafety()
    {
        ThreadWrapper[] threads = new ThreadWrapper[TestUtil.NextInt(Random(), 4, 10)];
        AtomicBoolean failed = new AtomicBoolean();
        int iters = AtLeast(200);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            for (int i = 0; i < threads.Length; i++)
            {
                int threadID = i;
                threads[i] = new AnonymousThreadWrapper(this, iters, failed, threadID, dir);
                threads[i].Start();
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }
        }

        AssertFalse(failed.Get());
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                for (int iter = 0; iter < iters && failed.Get() == false; iter++)
                {
                    this.pclass.CheckSort(dir, new OfflineSorter(dir, "foo_" + threadID + "_" + iter), this.pclass.GenerateRandom(1024));
                }
            }
            catch (Exception th)
            {
                failed.Set(true);
                throw new Exception(nameof(Exception), th);
            }
        }

        private readonly TestOfflineSorter pclass;
        private readonly int iters;
        private readonly AtomicBoolean failed;
        private readonly int threadID;
        private readonly Store.Directory dir;

        public AnonymousThreadWrapper(TestOfflineSorter pclass, int iters, AtomicBoolean failed, int threadID, Store.Directory dir)
        {
            this.pclass = pclass;
            this.iters = iters;
            this.failed = failed;
            this.threadID = threadID;
            this.dir = dir;
        }
    }

    /// <summary>
    /// Make sure corruption on the incoming (unsorted) file is caught, even if the corruption didn't
    /// confuse OfflineSorter!
    /// </summary>
    public virtual void TestBitFlippedOnInput1()
    {
        using (Lucene.Store.Directory dir0 = NewMockDirectory())
        {
            Lucene.Store.Directory dir = new AnonymousFilterDirectory(dir0);
            Lucene.Store.IndexOutput unsorted = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
            WriteAll(unsorted, GenerateFixed(10 * 1024));
            Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                new OfflineSorter(dir, "foo").Sort(unsorted.GetName());
            }));
            AssertTrue(e.GetMessage().Contains("checksum failed (hardware problem?)"));
        }
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        private readonly Store.Directory dir0;

        public AnonymousFilterDirectory(Store.Directory dir0) : base(dir0)
        {
            this.dir0 = dir0;
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            Lucene.Store.IndexOutput @out = @in.CreateTempOutput(prefix, suffix, context);
            if (prefix.Equals("unsorted"))
            {
                return new CorruptingIndexOutput(dir0, 22, @out);
            }
            else
            {
                return @out;
            }
        }
    }

    /// <summary>
    /// Make sure corruption on the incoming (unsorted) file is caught, if the corruption did confuse
    /// OfflineSorter!
    /// </summary>
    public virtual void TestBitFlippedOnInput2()
    {
        using (Lucene.Store.Directory dir0 = NewMockDirectory())
        {
            Lucene.Store.Directory dir = new AnonymousFilterDirectory1(dir0);
            Lucene.Store.IndexOutput unsorted = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
            WriteAll(unsorted, GenerateFixed(5 * 1024));
            // This corruption made OfflineSorter fail with its own exception, but we verify and throw a
            // CorruptIndexException
            // instead when checksums don't match.
            Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                new OfflineSorter(dir, "foo").Sort(unsorted.GetName());
            }));
            AssertTrue(e.GetMessage().Contains("checksum failed (hardware problem?)"));
        }
    }

    private sealed class AnonymousCorruptingIndexOutput : CorruptingIndexOutput
    {
        private readonly Store.Directory dir0;

        public AnonymousCorruptingIndexOutput(Store.Directory dir0, long byteToCorrupt, IndexOutput @out) : base(dir0, byteToCorrupt, @out)
        {
            this.dir0 = dir0;
        }

        protected override void CorruptFile()
        {
            string newTempName;
            using (Lucene.Store.IndexOutput tmpOut = dir0.CreateTempOutput("tmp", "tmp", this.pclass.IOContext.DEFAULT))
            using (IndexInput @in = dir0.OpenInput(@out.GetName(), this.pclass.IOContext.DEFAULT))
            {
                newTempName = tmpOut.GetName();
                // Replace length at the end with a too-long value:
                short v = @in.ReadShort();
                AssertEquals(256, v);
                tmpOut.WriteShort(short.MaxValue);
                tmpOut.CopyBytes(@in, @in.Length() - sizeof(short));
            }

            // Delete original and copy corrupt version back:
            dir0.DeleteFile(@out.GetName());
            dir0.CopyFrom(dir0, newTempName, @out.GetName(), this.pclass.IOContext.DEFAULT);
            dir0.DeleteFile(newTempName);
        }

        private readonly Lucene.Store.Directory dir0;
        private readonly long byteToCorrupt;
        private readonly Lucene.Store.IndexOutput @out;
        private readonly AnonymousFilterDirectory1 pclass;
        public AnonymousCorruptingIndexOutput(Lucene.Store.Directory dir0, long byteToCorrupt, Lucene.Store.IndexOutput @out, AnonymousFilterDirectory1 pclass) : base(dir0, byteToCorrupt, @out)
        {
            this.dir0 = dir0;
            this.@out = @out;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousFilterDirectory1 : FilterDirectory
    {
        private Store.Directory dir0;

        public AnonymousFilterDirectory1(Store.Directory dir0) : base(dir0)
        {
            this.dir0 = dir0;
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            Lucene.Store.IndexOutput @out = @in.CreateTempOutput(prefix, suffix, context);
            if (prefix.Equals("unsorted"))
            {
                return new AnonymousCorruptingIndexOutput(dir0, 22, @out, this);
            }
            else
            {
                return @out;
            }
        }
    }

    /// <summary>
    /// Make sure corruption on a temp file (partition) is caught, even if the corruption didn't
    /// confuse OfflineSorter!
    /// </summary>
    public virtual void TestBitFlippedOnPartition1()
    {
        using (Lucene.Store.Directory dir0 = NewMockDirectory())
        {
            Lucene.Store.Directory dir = new AnonymousFilterDirectory2(dir0);
            Lucene.Store.IndexOutput unsorted = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
            WriteAll(unsorted, GenerateFixed((int)((OfflineSorter.MB * 3))));
            Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(1), 10, -1, null, 0).Sort(unsorted.GetName());
            }));
            AssertTrue(e.GetMessage().Contains("checksum failed (hardware problem?)"));
        }
    }

    private sealed class AnonymousFilterDirectory2 : FilterDirectory
    {
        private readonly Store.Directory dir0;
        internal bool corrupted;
        public AnonymousFilterDirectory2(Store.Directory dir0) : base(dir0)
        {
            this.dir0 = dir0;
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            Lucene.Store.IndexOutput @out = @in.CreateTempOutput(prefix, suffix, context);
            if (corrupted == false && suffix.Equals("sort"))
            {
                corrupted = true;
                return new CorruptingIndexOutput(dir0, 544677, @out);
            }
            else
            {
                return @out;
            }
        }
    }

    /// <summary>
    /// Make sure corruption on a temp file (partition) is caught, if the corruption did confuse
    /// OfflineSorter!
    /// </summary>
    public virtual void TestBitFlippedOnPartition2()
    {
        using (Lucene.Store.Directory dir0 = NewMockDirectory())
        {
            Lucene.Store.Directory dir = new AnonymousFilterDirectory3(dir0);
            Lucene.Store.IndexOutput unsorted = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
            WriteAll(unsorted, GenerateFixed((int)((OfflineSorter.MB * 3))));
            Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(1), 10, -1, null, 0).Sort(unsorted.GetName());
            }));
            AssertTrue(e.GetMessage().Contains("checksum failed (hardware problem?)"));
        }
    }

    private sealed class AnonymousCorruptingIndexOutput1 : CorruptingIndexOutput
    {
        private readonly Store.Directory dir0;

        public AnonymousCorruptingIndexOutput1(Store.Directory dir0, long byteToCorrupt, IndexOutput @out) : base(dir0, byteToCorrupt, @out)
        {
            this.dir0 = dir0;
        }

        protected override void CorruptFile()
        {
            string newTempName;
            using (Lucene.Store.IndexOutput tmpOut = dir0.CreateTempOutput("tmp", "tmp", this.pclass.IOContext.DEFAULT))
            using (IndexInput @in = dir0.OpenInput(@out.GetName(), this.pclass.IOContext.DEFAULT))
            {
                newTempName = tmpOut.GetName();
                tmpOut.CopyBytes(@in, 1025905);
                short v = @in.ReadShort();
                AssertEquals(254, v);
                tmpOut.WriteShort(short.MaxValue);
                tmpOut.CopyBytes(@in, @in.Length() - 1025905 - sizeof(short));
            }

            // Delete original and copy corrupt version back:
            dir0.DeleteFile(@out.GetName());
            dir0.CopyFrom(dir0, newTempName, @out.GetName(), this.pclass.IOContext.DEFAULT);
            dir0.DeleteFile(newTempName);
        }

        private readonly Lucene.Store.Directory dir0;
        private readonly long byteToCorrupt;
        private readonly Lucene.Store.IndexOutput @out;
        private readonly AnonymousFilterDirectory3 pclass;
        public AnonymousCorruptingIndexOutput1(Lucene.Store.Directory dir0, long byteToCorrupt, Lucene.Store.IndexOutput @out, AnonymousFilterDirectory3 pclass) : base(dir0, byteToCorrupt, @out)
        {
            this.dir0 = dir0;
            this.@out = @out;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousFilterDirectory3 : FilterDirectory
    {
        private readonly Store.Directory dir0;
        internal bool corrupted;
        public AnonymousFilterDirectory3(Store.Directory dir0) : base(dir0)
        {
            this.dir0 = dir0;
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            Lucene.Store.IndexOutput @out = @in.CreateTempOutput(prefix, suffix, context);
            if (corrupted == false && suffix.Equals("sort"))
            {
                corrupted = true;
                return new AnonymousCorruptingIndexOutput1(dir0, 544677, @out, this);
            }
            else
            {
                return @out;
            }
        }
    }

    [Nightly]
    public virtual void TestFixedLengthHeap()
    {
        // Make sure the RAM accounting is correct, i.e. if we are sorting fixed width
        // ints (4 bytes) then the heap used is really only 4 bytes per value:
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput @out = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
        using (ByteSequencesWriter w = new OfflineSorter.ByteSequencesWriter(@out))
        {
            byte[] bytes = new byte[sizeof(int)];
            for (int i = 0; i < 1024 * 1024; i++)
            {
                Random().NextBytes(bytes);
                w.Write(bytes);
            }

            CodecUtil.WriteFooter(@out);
        }

        ExecutorService exec = RandomExecutorServiceOrNull();
        OfflineSorter sorter = new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(4), OfflineSorter.MAX_TEMPFILES, sizeof(int), exec, TestUtil.NextInt(Random(), 1, 4));
        sorter.Sort(@out.GetName());
        if (exec != null)
        {
            exec.ShutdownNow();
        }

        // 1 MB of ints with 4 MH heap allowed should have been sorted in a single heap partition:
        AssertEquals(0, sorter.sortInfo.mergeRounds);
        dir.Dispose();
    }

    public virtual void TestFixedLengthLiesLiesLies()
    {
        // Make sure OfflineSorter catches me if I lie about the fixed value length:
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput @out = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
        using (ByteSequencesWriter w = new OfflineSorter.ByteSequencesWriter(@out))
        {
            byte[] bytes = new byte[sizeof(int)];
            Random().NextBytes(bytes);
            w.Write(bytes);
            CodecUtil.WriteFooter(@out);
        }

        OfflineSorter sorter = new OfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(4), OfflineSorter.MAX_TEMPFILES, sizeof(long), null, 0);
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            sorter.Sort(@out.GetName());
        }));
        AssertEquals("value length is 4 but is supposed to always be 8", e.GetMessage());
        dir.Dispose();
    }

    // OfflineSorter should not call my BytesSequencesReader.next() again after it already returned
    // null:
    public virtual void TestOverNext()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput @out = dir.CreateTempOutput("unsorted", "tmp", IOContext.DEFAULT);
        using (ByteSequencesWriter w = new OfflineSorter.ByteSequencesWriter(@out))
        {
            byte[] bytes = new byte[sizeof(int)];
            Random().NextBytes(bytes);
            w.Write(bytes);
            CodecUtil.WriteFooter(@out);
        }

        new AnonymousOfflineSorter(dir, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(4), OfflineSorter.MAX_TEMPFILES, sizeof(int), null, 0).Sort(@out.GetName());
        dir.Dispose();
    }

    private sealed class AnonymousLuceneUtilOfflineSorterByteSequencesReader : Lucene.Util.OfflineSorter.ByteSequencesReader
    {
        private bool alreadyEnded;
        public override BytesRef Next()
        {
            // if we returned null already, OfflineSorter should not call next() again
            AssertFalse(alreadyEnded);
            BytesRef result = other.Next();
            if (result == null)
            {
                alreadyEnded = true;
            }

            return result;
        }

        public override void Dispose()
        {
            other.Dispose();
        }

        private readonly Lucene.Store.ChecksumIndexInput @in;
        private readonly string name;
        private readonly Lucene.Util.OfflineSorter.ByteSequencesReader other;
        public AnonymousLuceneUtilOfflineSorterByteSequencesReader(Lucene.Store.ChecksumIndexInput @in, string name, Lucene.Util.OfflineSorter.ByteSequencesReader other) : base(@in, name)
        {
            this.@in = @in;
            this.name = name;
            this.other = other;
        }
    }

    private sealed class AnonymousOfflineSorter : OfflineSorter
    {
        public AnonymousOfflineSorter(Store.Directory dir, string tempFileNamePrefix, IComparer<BytesRef> comparator, BufferSize ramBufferSize, int maxTempfiles, int valueLength, ExecutorService exec, int maxPartitionsInRAM) : base(dir, tempFileNamePrefix, comparator, ramBufferSize, maxTempfiles, valueLength, exec, maxPartitionsInRAM)
        {
        }

        protected override Lucene.Util.OfflineSorter.ByteSequencesReader GetReader(Lucene.Store.ChecksumIndexInput @in, string name)
        {
            Lucene.Util.OfflineSorter.ByteSequencesReader other = base.GetReader(@in, name);
            return new AnonymousLuceneUtilOfflineSorterByteSequencesReader(@in, name, other);
        }
    }

    public virtual void TestInvalidFixedLength()
    {
        ArgumentException e;
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new OfflineSorter(null, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(1), OfflineSorter.MAX_TEMPFILES, 0, null, 0);
        }));
        AssertEquals("valueLength must be 1 .. 32767; got: 0", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new OfflineSorter(null, "foo", OfflineSorter.DEFAULT_COMPARATOR, BufferSize.Megabytes(1), OfflineSorter.MAX_TEMPFILES, int.MaxValue, null, 0);
        }));
        AssertEquals("valueLength must be 1 .. 32767; got: 2147483647", e.GetMessage());
    }
}