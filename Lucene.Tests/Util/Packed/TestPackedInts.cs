using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Util.Packed.PackedInts;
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

namespace Lucene.Util.Packed;
public class TestPackedInts : LuceneTestCase
{
    public virtual void TestByteCount()
    {
        int iters = AtLeast(3);
        for (int i = 0; i < iters; ++i)
        {
            int valueCount = RandomNumbers.RandomIntBetween(Random(), 1, int.MaxValue);
            foreach (PackedInts.Format format in Enum.GetValues<PackedInts.Format>())
            {
                for (int bpv = 1; bpv <= 64; ++bpv)
                {
                    long byteCount = format.ByteCount(PackedInts.VERSION_CURRENT, valueCount, bpv);
                    string msg = "format=" + format + ", byteCount=" + byteCount + ", valueCount=" + valueCount + ", bpv=" + bpv;
                    AssertTrue(msg, byteCount * 8 >= (long)(valueCount) * bpv);
                    if (format == PackedInts.Format.PACKED)
                    {
                        AssertTrue(msg, (byteCount - 1) * 8 < (long)(valueCount) * bpv);
                    }
                }
            }
        }
    }

    public virtual void TestBitsRequired()
    {
        AssertEquals(61, PackedInts.BitsRequired((long)(Math.Pow(2, 61)) - 1));
        AssertEquals(61, PackedInts.BitsRequired(0x1FFFFFFFFFFFFFFFL));
        AssertEquals(62, PackedInts.BitsRequired(0x3FFFFFFFFFFFFFFFL));
        AssertEquals(63, PackedInts.BitsRequired(0x7FFFFFFFFFFFFFFFL));
        AssertEquals(64, PackedInts.UnsignedBitsRequired(-1L));
        AssertEquals(64, PackedInts.UnsignedBitsRequired(long.MinValue));
        AssertEquals(1, PackedInts.BitsRequired(0L));
    }

    public virtual void TestBitsRequiredInt()
    {
        AssertEquals(29, PackedInts.BitsRequired((int)(Math.Pow(2, 29)) - 1));
        AssertEquals(30, PackedInts.BitsRequired(0x3FFFFFFF));
        AssertEquals(31, PackedInts.BitsRequired(0x7FFFFFFF));
        AssertEquals(32, PackedInts.UnsignedBitsRequired(-1));
        AssertEquals(32, PackedInts.UnsignedBitsRequired(int.MinValue));
        AssertEquals(1, PackedInts.BitsRequired(0));
    }

    public virtual void TestMaxValues()
    {
        AssertEquals("1 bit -> max == 1", 1, PackedInts.MaxValue(1));
        AssertEquals("2 bit -> max == 3", 3, PackedInts.MaxValue(2));
        AssertEquals("8 bit -> max == 255", 255, PackedInts.MaxValue(8));
        AssertEquals("63 bit -> max == long.MaxValue", long.MaxValue, PackedInts.MaxValue(63));
        AssertEquals("64 bit -> max == long.MaxValue (same as for 63 bit)", long.MaxValue, PackedInts.MaxValue(64));
    }

    public virtual void DoTestPackedInts()
    {
        int num = AtLeast(3);
        for (int iter = 0; iter < num; iter++)
        {
            for (int nbits = 1; nbits <= 64; nbits++)
            {
                long maxValue = PackedInts.MaxValue(nbits);
                int valueCount = TestUtil.NextInt(Random(), 1, 600);
                int bufferSize = Random().NextBoolean() ? TestUtil.NextInt(Random(), 0, 48) : TestUtil.NextInt(Random(), 0, 4096);
                Lucene.Store.Directory d = NewDirectory();
                Lucene.Store.IndexOutput @out = d.CreateOutput("out.bin", NewIOContext(Random()));
                int mem = Random().NextInt(2 * PackedInts.DEFAULT_BUFFER_SIZE);
                PackedInts.Writer w = PackedInts.GetWriterNoHeader(@out, PackedInts.Format.PACKED, valueCount, nbits, mem);
                long startFp = @out.GetFilePointer();
                int actualValueCount = Random().NextBoolean() ? valueCount : TestUtil.NextInt(Random(), 0, valueCount);
                long[] values = new long[valueCount];
                for (int i = 0; i < actualValueCount; i++)
                {
                    if (nbits == 64)
                    {
                        values[i] = Random().NextLong();
                    }
                    else
                    {
                        values[i] = TestUtil.NextLong(Random(), 0, maxValue);
                    }

                    w.Add(values[i]);
                }

                w.Finish();
                long fp = @out.GetFilePointer();
                @out.Dispose();
                // ensure that finish() added the (valueCount-actualValueCount) missing values
                long bytes = w.GetFormat().ByteCount(PackedInts.VERSION_CURRENT, valueCount, w.bitsPerValue);
                AssertEquals(bytes, fp - startFp);
                {
                    // test reader iterator next
                    IndexInput @in = d.OpenInput("out.bin", NewIOContext(Random()));
                    PackedInts.ReaderIterator r = PackedInts.GetReaderIteratorNoHeader(@in, PackedInts.Format.PACKED, PackedInts.VERSION_CURRENT, valueCount, nbits, bufferSize);
                    for (int i = 0; i < valueCount; i++)
                    {
                        AssertEquals("index=" + i + " valueCount=" + valueCount + " nbits=" + nbits + " for " + r.GetType().GetSimpleName(), values[i], r.Next());
                        AssertEquals(i, r.Ord());
                    }

                    AssertEquals(fp, @in.GetFilePointer());
                    @in.Dispose();
                }

                {
                    // test reader iterator bulk next
                    IndexInput @in = d.OpenInput("out.bin", NewIOContext(Random()));
                    PackedInts.ReaderIterator r = PackedInts.GetReaderIteratorNoHeader(@in, PackedInts.Format.PACKED, PackedInts.VERSION_CURRENT, valueCount, nbits, bufferSize);
                    int i = 0;
                    while (i < valueCount)
                    {
                        int count = TestUtil.NextInt(Random(), 1, 95);
                        LongsRef next = r.Next(count);
                        for (int k = 0; k < next.length; ++k)
                        {
                            AssertEquals("index=" + i + " valueCount=" + valueCount + " nbits=" + nbits + " for " + r.GetType().GetSimpleName(), values[i + k], next.longs[next.offset + k]);
                        }

                        i += next.length;
                    }

                    AssertEquals(fp, @in.GetFilePointer());
                    @in.Dispose();
                }

                d.Dispose();
            }
        }
    }

    public virtual void TestEndPointer()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int valueCount = RandomNumbers.RandomIntBetween(Random(), 1, 1000);
        Lucene.Store.IndexOutput @out = dir.CreateOutput("tests.bin", NewIOContext(Random()));
        for (int i = 0; i < valueCount; ++i)
        {
            @out.WriteLong(0);
        }

        @out.Dispose();
        IndexInput @in = dir.OpenInput("tests.bin", NewIOContext(Random()));
        for (int version = PackedInts.VERSION_START; version <= PackedInts.VERSION_CURRENT; ++version)
        {
            for (int bpv = 1; bpv <= 64; ++bpv)
            {
                foreach (PackedInts.Format format in Enum.GetValues<PackedInts.Format>())
                {
                    if (!format.IsSupported(bpv))
                    {
                        continue;
                    }

                    long byteCount = format.ByteCount(version, valueCount, bpv);
                    string msg = "format=" + format + ",version=" + version + ",valueCount=" + valueCount + ",bpv=" + bpv;
                    // test iterator
                    @in.Seek(0L);
                    PackedInts.ReaderIterator it = PackedInts.GetReaderIteratorNoHeader(@in, format, version, valueCount, bpv, RandomNumbers.RandomIntBetween(Random(), 1, 1 << 16));
                    for (int i = 0; i < valueCount; ++i)
                    {
                        it.Next();
                    }

                    AssertEquals(msg, byteCount, @in.GetFilePointer());
                }
            }
        }

        @in.Dispose();
        dir.Dispose();
    }

    public virtual void TestControlledEquality()
    {
        int VALUE_COUNT = 255;
        int BITS_PER_VALUE = 8;
        List<PackedInts.Mutable> packedInts = CreatePackedInts(VALUE_COUNT, BITS_PER_VALUE);
        foreach (PackedInts.Mutable packedInt in packedInts)
        {
            for (int i = 0; i < packedInt.Size(); i++)
            {
                packedInt[i] = i + 1;
            }
        }

        AssertListEquality(packedInts);
    }

    public virtual void TestRandomBulkCopy()
    {
        Random random = Random();
        int numIters = AtLeast(random, 3);
        for (int iter = 0; iter < numIters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            int valueCount = TEST_NIGHTLY ? AtLeast(random, 100000) : AtLeast(random, 10000);
            int bits1 = TestUtil.NextInt(random, 1, 64);
            int bits2 = TestUtil.NextInt(random, 1, 64);
            if (bits1 > bits2)
            {
                int tmp = bits1;
                bits1 = bits2;
                bits2 = tmp;
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("  valueCount=" + valueCount + " bits1=" + bits1 + " bits2=" + bits2);
            }

            PackedInts.Mutable packed1 = PackedInts.GetMutable(valueCount, bits1, PackedInts.COMPACT);
            PackedInts.Mutable packed2 = PackedInts.GetMutable(valueCount, bits2, PackedInts.COMPACT);
            long maxValue = PackedInts.MaxValue(bits1);
            for (int i = 0; i < valueCount; i++)
            {
                long val = TestUtil.NextLong(random, 0, maxValue);
                packed1[i] = val;
                packed2[i] = val;
            }

            long[] buffer = new long[valueCount];
            // Copy random slice over, 20 times:
            for (int iter2 = 0; iter2 < 20; iter2++)
            {
                int start = random.NextInt(valueCount - 1);
                int len = TestUtil.NextInt(random, 1, valueCount - start);
                int offset;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  copy " + len + " values @ " + start);
                }

                if (len == valueCount)
                {
                    offset = 0;
                }
                else
                {
                    offset = random.NextInt(valueCount - len);
                }

                if (random.NextBoolean())
                {
                    int got = packed1.Get(start, buffer, offset, len);
                    AssertTrue(got <= len);
                    int sot = packed2.Set(start, buffer, offset, got);
                    AssertTrue(sot <= got);
                }
                else
                {
                    PackedInts.Copy(packed1, offset, packed2, offset, len, random.NextInt(10 * len));
                } /*
        for(int i=0;i<valueCount;i++) {
          assertEquals("value " + i, packed1.get(i), packed2.get(i));
        }
        */
            }

            for (int i = 0; i < valueCount; i++)
            {
                AssertEquals("value " + i, packed1[i], packed2[i]);
            }
        }
    }

    public virtual void TestRandomEquality()
    {
        int numIters = TEST_NIGHTLY ? AtLeast(2) : 1;
        for (int i = 0; i < numIters; ++i)
        {
            int valueCount = TestUtil.NextInt(Random(), 1, 300);
            for (int bitsPerValue = 1; bitsPerValue <= 64; bitsPerValue++)
            {
                AssertRandomEquality(valueCount, bitsPerValue, Random().NextInt());
            }
        }
    }

    private static void AssertRandomEquality(int valueCount, int bitsPerValue, int randomSeed)
    {
        List<PackedInts.Mutable> packedInts = CreatePackedInts(valueCount, bitsPerValue);
        foreach (PackedInts.Mutable packedInt in packedInts)
        {
            try
            {
                Fill(packedInt, bitsPerValue, randomSeed);
            }
            catch (Exception e)
            {
                e.PrintStackTrace(DummySystem.err);
                Fail(String.Format(Locale.ROOT, "Exception while filling {0}: valueCount={1}, bitsPerValue={2}", packedInt.GetType().GetSimpleName(), valueCount, bitsPerValue));
            }
        }

        AssertListEquality(packedInts);
    }

    private static List<PackedInts.Mutable> CreatePackedInts(int valueCount, int bitsPerValue)
    {
        List<PackedInts.Mutable> packedInts = new List<PackedInts.Mutable>();
        packedInts.Add(new Packed64(valueCount, bitsPerValue));
        for (int bpv = bitsPerValue; bpv <= Packed64SingleBlock.MAX_SUPPORTED_BITS_PER_VALUE; ++bpv)
        {
            if (Packed64SingleBlock.IsSupported(bpv))
            {
                packedInts.Add(Packed64SingleBlock.Create(valueCount, bpv));
            }
        }

        return packedInts;
    }

    private static void Fill(PackedInts.Mutable packedInt, int bitsPerValue, int randomSeed)
    {
        Random rnd2 = new Random(randomSeed);
        long maxValue = bitsPerValue == 64 ? long.MaxValue : (1L << bitsPerValue) - 1;
        for (int i = 0; i < packedInt.Size(); i++)
        {
            long value = bitsPerValue == 64 ? Random().NextLong() : TestUtil.NextLong(rnd2, 0, maxValue);
            packedInt[i] = value;
            AssertEquals(String.Format(Locale.ROOT, "The set/get of the value at index {0} should match for {1}", i, packedInt.GetType().GetSimpleName()), value, packedInt[i]);
        }
    }

    private static void AssertListEquality(IReadOnlyList<PackedInts.Reader> packedInts)
    {
        AssertListEquality("", packedInts);
    }

    private static void AssertListEquality(string message, IReadOnlyList<PackedInts.Reader> packedInts)
    {
        if (packedInts.Count == 0)
        {
            return;
        }

        PackedInts.Reader @base = packedInts[0];
        int valueCount = @base.Size();
        foreach (PackedInts.Reader packedInt in packedInts)
        {
            AssertEquals(message + ". The number of values should be the same ", valueCount, packedInt.Size());
        }

        for (int i = 0; i < valueCount; i++)
        {
            for (int j = 1; j < packedInts.Count; j++)
            {
                AssertEquals(String.Format(Locale.ROOT, "{0}. The value at index {1} should be the same for {2} and {3}", message, i, @base.GetType().GetSimpleName(), packedInts[j].GetType().GetSimpleName()), @base[i], packedInts[j][i]);
            }
        }
    }

    public virtual void TestSecondaryBlockChange()
    {
        PackedInts.Mutable mutable = new Packed64(26, 5);
        mutable[24] = 31;
        AssertEquals("The value #24 should be correct", 31, mutable[24]);
        mutable[4] = 16;
        AssertEquals("The value #24 should remain unchanged", 31, mutable[24]);
    }

    /*
     * Check if the structures properly handle the case where
     * index * bitsPerValue > int.MaxValue
     *
     * NOTE: this test allocates 256 MB
     */
    [SkippableFact("See LUCENE-4488")]
    public virtual void TestIntOverflow()
    {
        int INDEX = (int)(Math.Pow(2, 30)) + 1;
        int BITS = 2;
        Packed64 p64 = null;
        try
        {
            p64 = new Packed64(INDEX, BITS);
        }
        catch (OutOfMemoryException _)
        {
        }

        if (p64 != null)
        {
            p64[INDEX - 1] = 1;
            AssertEquals("The value at position " + (INDEX - 1) + " should be correct for Packed64", 1, p64[INDEX - 1]);
            p64 = null;
        }

        Packed64SingleBlock p64sb = null;
        try
        {
            p64sb = Packed64SingleBlock.Create(INDEX, BITS);
        }
        catch (OutOfMemoryException _)
        {
        }

        if (p64sb != null)
        {
            p64sb[INDEX - 1] = 1;
            AssertEquals("The value at position " + (INDEX - 1) + " should be correct for " + p64sb.GetType().GetSimpleName(), 1, p64sb[INDEX - 1]);
        }
    }

    public virtual void TestFill()
    {
        int valueCount = 1111;
        int from = Random().NextInt(valueCount + 1);
        int to = from + Random().NextInt(valueCount + 1 - from);
        for (int bpv = 1; bpv <= 64; ++bpv)
        {
            long val = TestUtil.NextLong(Random(), 0, PackedInts.MaxValue(bpv));
            IList<PackedInts.Mutable> packedInts = CreatePackedInts(valueCount, bpv);
            foreach (PackedInts.Mutable ints in packedInts)
            {
                string msg = ints.GetType().GetSimpleName() + " bpv=" + bpv + ", from=" + from + ", to=" + to + ", val=" + val;
                ints.Fill(0, ints.Size(), 1);
                ints.Fill(from, to, val);
                for (int i = 0; i < ints.Size(); ++i)
                {
                    if (i >= from && i < to)
                    {
                        AssertEquals(msg + ", i=" + i, val, ints[i]);
                    }
                    else
                    {
                        AssertEquals(msg + ", i=" + i, 1, ints[i]);
                    }
                }
            }
        }
    }

    public virtual void TestPackedIntsNull()
    {
        // must be > 10 for the bulk reads below
        int size = TestUtil.NextInt(Random(), 11, 256);
        PackedInts.Reader packedInts = PackedInts.NullReader.ForCount(size);
        AssertEquals(0, packedInts[TestUtil.NextInt(Random(), 0, size - 1)]);
        long[] arr = new long[size + 10];
        int r;
        DummyArrays.Fill(arr, 1);
        r = packedInts.Get(0, arr, 0, size - 1);
        AssertEquals(size - 1, r);
        for (r--; r >= 0; r--)
        {
            AssertEquals(0, arr[r]);
        }

        DummyArrays.Fill(arr, 1);
        r = packedInts.Get(10, arr, 0, size + 10);
        AssertEquals(size - 10, r);
        for (int i = 0; i < size - 10; i++)
        {
            AssertEquals(0, arr[i]);
        }
    }

    public virtual void TestBulkGet()
    {
        int valueCount = 1111;
        int index = Random().NextInt(valueCount);
        int len = TestUtil.NextInt(Random(), 1, valueCount * 2);
        int off = Random().NextInt(77);
        for (int bpv = 1; bpv <= 64; ++bpv)
        {
            long mask = PackedInts.MaxValue(bpv);
            IList<PackedInts.Mutable> packedInts = CreatePackedInts(valueCount, bpv);
            foreach (PackedInts.Mutable ints in packedInts)
            {
                for (int i = 0; i < ints.Size(); ++i)
                {
                    ints[i] = (31L * i - 1099) & mask;
                }

                long[] arr = new long[off + len];
                string msg = ints.GetType().GetSimpleName() + " valueCount=" + valueCount + ", index=" + index + ", len=" + len + ", off=" + off;
                int gets = ints.Get(index, arr, off, len);
                AssertTrue(msg, gets > 0);
                AssertTrue(msg, gets <= len);
                AssertTrue(msg, gets <= ints.Size() - index);
                for (int i = 0; i < arr.Length; ++i)
                {
                    string m = msg + ", i=" + i;
                    if (i >= off && i < off + gets)
                    {
                        AssertEquals(m, ints[i - off + index], arr[i]);
                    }
                    else
                    {
                        AssertEquals(m, 0, arr[i]);
                    }
                }
            }
        }
    }

    public virtual void TestBulkSet()
    {
        int valueCount = 1111;
        int index = Random().NextInt(valueCount);
        int len = TestUtil.NextInt(Random(), 1, valueCount * 2);
        int off = Random().NextInt(77);
        long[] arr = new long[off + len];
        for (int bpv = 1; bpv <= 64; ++bpv)
        {
            long mask = PackedInts.MaxValue(bpv);
            IList<PackedInts.Mutable> packedInts = CreatePackedInts(valueCount, bpv);
            for (int i = 0; i < arr.Length; ++i)
            {
                arr[i] = (31L * i + 19) & mask;
            }

            foreach (PackedInts.Mutable ints in packedInts)
            {
                string msg = ints.GetType().GetSimpleName() + " valueCount=" + valueCount + ", index=" + index + ", len=" + len + ", off=" + off;
                int sets = ints.Set(index, arr, off, len);
                AssertTrue(msg, sets > 0);
                AssertTrue(msg, sets <= len);
                for (int i = 0; i < ints.Size(); ++i)
                {
                    string m = msg + ", i=" + i;
                    if (i >= index && i < index + sets)
                    {
                        AssertEquals(m, arr[off - index + i], ints[i]);
                    }
                    else
                    {
                        AssertEquals(m, 0, ints[i]);
                    }
                }
            }
        }
    }

    public virtual void TestCopy()
    {
        int valueCount = TestUtil.NextInt(Random(), 5, 600);
        int off1 = Random().NextInt(valueCount);
        int off2 = Random().NextInt(valueCount);
        int len = Random().NextInt(Math.Min(valueCount - off1, valueCount - off2));
        int mem = Random().NextInt(1024);
        for (int bpv = 1; bpv <= 64; ++bpv)
        {
            long mask = PackedInts.MaxValue(bpv);
            foreach (PackedInts.Mutable r1 in CreatePackedInts(valueCount, bpv))
            {
                for (int i = 0; i < r1.Size(); ++i)
                {
                    r1[i] = (31L * i - 1023) & mask;
                }

                foreach (PackedInts.Mutable r2 in CreatePackedInts(valueCount, bpv))
                {
                    string msg = "src=" + r1 + ", dest=" + r2 + ", srcPos=" + off1 + ", destPos=" + off2 + ", len=" + len + ", mem=" + mem;
                    PackedInts.Copy(r1, off1, r2, off2, len, mem);
                    for (int i = 0; i < r2.Size(); ++i)
                    {
                        string m = msg + ", i=" + i;
                        if (i >= off2 && i < off2 + len)
                        {
                            AssertEquals(m, r1[i - off2 + off1], r2[i]);
                        }
                        else
                        {
                            AssertEquals(m, 0, r2[i]);
                        }
                    }
                }
            }
        }
    }

    public virtual void TestGrowableWriter()
    {
        int valueCount = 113 + Random().NextInt(1111);
        GrowableWriter wrt = new GrowableWriter(1, valueCount, PackedInts.DEFAULT);
        wrt[4] = 2;
        wrt[7] = 10;
        wrt[valueCount - 10] = 99;
        wrt[99] = 999;
        wrt[valueCount - 1] = 1 << 10;
        AssertEquals(1 << 10, wrt[valueCount - 1]);
        wrt[99] = (1 << 23) - 1;
        AssertEquals(1 << 10, wrt[valueCount - 1]);
        wrt[1] = long.MaxValue;
        wrt[2] = -3;
        AssertEquals(64, wrt.GetBitsPerValue());
        AssertEquals(1 << 10, wrt[valueCount - 1]);
        AssertEquals(long.MaxValue, wrt[1]);
        AssertEquals(-3L, wrt[2]);
        AssertEquals(2, wrt[4]);
        AssertEquals((1 << 23) - 1, wrt[99]);
        AssertEquals(10, wrt[7]);
        AssertEquals(99, wrt[valueCount - 10]);
        AssertEquals(1 << 10, wrt[valueCount - 1]);
        AssertEquals(RamUsageTester.RamUsed(wrt), wrt.RamBytesUsed());
    }

    public virtual void TestPagedGrowableWriter()
    {
        Random random = Random();
        int pageSize = 1 << (TestUtil.NextInt(random, 6, 30));
        // supports 0 values?
        PagedGrowableWriter writer = new PagedGrowableWriter(0, pageSize, TestUtil.NextInt(random, 1, 64), random.NextFloat());
        AssertEquals(0, writer.Size());
        // compare against AppendingDeltaPackedLongBuffer
        PackedLongValues.Builder buf = PackedLongValues.DeltaPackedBuilder(random.NextFloat());
        int size = TEST_NIGHTLY ? random.NextInt(1000000) : random.NextInt(100000);
        long max = 5;
        for (int i = 0; i < size; ++i)
        {
            buf.Add(TestUtil.NextLong(random, 0, max));
            if (Rarely(random))
            {
                max = PackedInts.MaxValue(Rarely(random) ? TestUtil.NextInt(random, 0, 63) : TestUtil.NextInt(random, 0, 31));
            }
        }

        writer = new PagedGrowableWriter(size, pageSize, TestUtil.NextInt(random, 1, 64), random.NextFloat());
        AssertEquals(size, writer.Size());
        Lucene.Util.LongValues values = buf.Build();
        for (int i = size - 1; i >= 0; --i)
        {
            writer[i] = values[i];
        }

        for (int i = 0; i < size; ++i)
        {
            AssertEquals(values[i], writer[i]);
        }

        // test ramBytesUsed
        AssertEquals((double)(RamUsageTester.RamUsed(writer)), (double)(writer.RamBytesUsed()), 8.0D);
        // test copy
        PagedGrowableWriter copy = writer.Resize(TestUtil.NextLong(random, writer.Size() / 2, writer.Size() * 3 / 2));
        for (long i = 0; i < copy.Size(); ++i)
        {
            if (i < writer.Size())
            {
                AssertEquals(writer[i], copy[i]);
            }
            else
            {
                AssertEquals(0, copy[i]);
            }
        }

        // test grow
        PagedGrowableWriter grow = writer.Grow(TestUtil.NextLong(random, writer.Size() / 2, writer.Size() * 3 / 2));
        for (long i = 0; i < grow.Size(); ++i)
        {
            if (i < writer.Size())
            {
                AssertEquals(writer[i], grow[i]);
            }
            else
            {
                AssertEquals(0, grow[i]);
            }
        }
    }

    public virtual void TestPagedMutable()
    {
        Random random = Random();
        int bitsPerValue = TestUtil.NextInt(random, 1, 64);
        long max = PackedInts.MaxValue(bitsPerValue);
        int pageSize = 1 << (TestUtil.NextInt(random, 6, 30));
        // supports 0 values?
        PagedMutable writer = new PagedMutable(0, pageSize, bitsPerValue, random.NextFloat() / 2);
        AssertEquals(0, writer.Size());
        // compare against AppendingDeltaPackedLongBuffer
        PackedLongValues.Builder buf = PackedLongValues.DeltaPackedBuilder(random.NextFloat());
        int size = TEST_NIGHTLY ? random.NextInt(1000000) : random.NextInt(100000);
        for (int i = 0; i < size; ++i)
        {
            buf.Add(bitsPerValue == 64 ? random.NextLong() : TestUtil.NextLong(random, 0, max));
        }

        writer = new PagedMutable(size, pageSize, bitsPerValue, random.NextFloat());
        AssertEquals(size, writer.Size());
        Lucene.Util.LongValues values = buf.Build();
        for (int i = size - 1; i >= 0; --i)
        {
            writer[i] = values[i];
        }

        for (int i = 0; i < size; ++i)
        {
            AssertEquals(values[i], writer[i]);
        }

        // test ramBytesUsed
        AssertEquals(RamUsageTester.RamUsed(writer) - RamUsageTester.RamUsed(writer.format), writer.RamBytesUsed());
        // test copy
        PagedMutable copy = writer.Resize(TestUtil.NextLong(random, writer.Size() / 2, writer.Size() * 3 / 2));
        for (long i = 0; i < copy.Size(); ++i)
        {
            if (i < writer.Size())
            {
                AssertEquals(writer[i], copy[i]);
            }
            else
            {
                AssertEquals(0, copy[i]);
            }
        }

        // test grow
        PagedMutable grow = writer.Grow(TestUtil.NextLong(random, writer.Size() / 2, writer.Size() * 3 / 2));
        for (long i = 0; i < grow.Size(); ++i)
        {
            if (i < writer.Size())
            {
                AssertEquals(writer[i], grow[i]);
            }
            else
            {
                AssertEquals(0, grow[i]);
            }
        }
    }

    // memory hole
    [Fact(Skip = "Memory Hole")]
    public virtual void TestPagedGrowableWriterOverflow()
    {
        long size = TestUtil.NextLong(Random(), 2 * (long)(int.MaxValue), 3 * (long)(int.MaxValue));
        int pageSize = 1 << (TestUtil.NextInt(Random(), 16, 30));
        PagedGrowableWriter writer = new PagedGrowableWriter(size, pageSize, 1, Random().NextFloat());
        long index = TestUtil.NextLong(Random(), (long)(int.MaxValue), size - 1);
        writer[index] = 2;
        AssertEquals(2, writer[index]);
        for (int i = 0; i < 1000000; ++i)
        {
            long idx = TestUtil.NextLong(Random(), 0, size);
            if (idx == index)
            {
                AssertEquals(2, writer[idx]);
            }
            else
            {
                AssertEquals(0, writer[idx]);
            }
        }
    }

    public virtual void TestEncodeDecode()
    {
        foreach (PackedInts.Format format in Enum.GetValues<PackedInts.Format>())
        {
            for (int bpv = 1; bpv <= 64; ++bpv)
            {
                if (!format.IsSupported(bpv))
                {
                    continue;
                }

                string msg = format + " " + bpv;
                PackedInts.Encoder encoder = PackedInts.GetEncoder(format, PackedInts.VERSION_CURRENT, bpv);
                PackedInts.Decoder decoder = PackedInts.GetDecoder(format, PackedInts.VERSION_CURRENT, bpv);
                int longBlockCount = encoder.LongBlockCount();
                int longValueCount = encoder.LongValueCount();
                int byteBlockCount = encoder.ByteBlockCount();
                int byteValueCount = encoder.ByteValueCount();
                AssertEquals(longBlockCount, decoder.LongBlockCount());
                AssertEquals(longValueCount, decoder.LongValueCount());
                AssertEquals(byteBlockCount, decoder.ByteBlockCount());
                AssertEquals(byteValueCount, decoder.ByteValueCount());
                int longIterations = Random().NextInt(100);
                int byteIterations = longIterations * longValueCount / byteValueCount;
                AssertEquals(longIterations * longValueCount, byteIterations * byteValueCount);
                int blocksOffset = Random().NextInt(100);
                int valuesOffset = Random().NextInt(100);
                int blocksOffset2 = Random().NextInt(100);
                int blocksLen = longIterations * longBlockCount;
                // 1. generate random inputs
                long[] blocks = new long[blocksOffset + blocksLen];
                for (int i = 0; i < blocks.Length; ++i)
                {
                    blocks[i] = Random().NextLong();
                    PackedInts.Format PACKED_SINGLE_BLOCK = PackedInts.Format.PACKED_SINGLE_BLOCK;
                    if (format == PACKED_SINGLE_BLOCK && 64 % bpv != 0)
                    {
                        // clear highest bits for packed
                        int toClear = 64 % bpv;
                        blocks[i] = (blocks[i] << toClear) >>> toClear;
                    }
                }

                // 2. decode
                long[] values = new long[valuesOffset + longIterations * longValueCount];
                decoder.Decode(blocks, blocksOffset, values, valuesOffset, longIterations);
                foreach (long value in values)
                {
                    AssertTrue(value <= PackedInts.MaxValue(bpv));
                }

                // test decoding to int[]
                int[] intValues;
                if (bpv <= 32)
                {
                    intValues = new int[values.Length];
                    decoder.Decode(blocks, blocksOffset, intValues, valuesOffset, longIterations);
                    AssertTrue(Equals(intValues, values));
                }
                else
                {
                    intValues = null;
                }

                // 3. re-encode
                long[] blocks2 = new long[blocksOffset2 + blocksLen];
                encoder.Encode(values, valuesOffset, blocks2, blocksOffset2, longIterations);
                AssertArrayEquals(msg, ArrayUtil.CopyOfSubArray(blocks, blocksOffset, blocks.Length), ArrayUtil.CopyOfSubArray(blocks2, blocksOffset2, blocks2.Length));
                // test encoding from int[]
                if (bpv <= 32)
                {
                    long[] subblocks3 = new long[blocks2.Length];
                    encoder.Encode(intValues, valuesOffset, subblocks3, blocksOffset2, longIterations);
                    AssertArrayEquals(msg, blocks2, subblocks3);
                }

                // 4. byte[] decoding
                byte[] byteBlocks = new byte[8 * blocks.Length];
                Special.ByteBuffer.Wrap(byteBlocks).AsLongBuffer().Put(blocks);
                long[] values2 = new long[valuesOffset + longIterations * longValueCount];
                decoder.Decode(byteBlocks, blocksOffset * 8, values2, valuesOffset, byteIterations);
                foreach (long value in values2)
                {
                    AssertTrue(msg, value <= PackedInts.MaxValue(bpv));
                }

                AssertArrayEquals(msg, values, values2);
                // test decoding to int[]
                if (bpv <= 32)
                {
                    int[] intValues2 = new int[values2.Length];
                    decoder.Decode(byteBlocks, blocksOffset * 8, intValues2, valuesOffset, byteIterations);
                    AssertTrue(msg, Equals(intValues2, values2));
                }

                // 5. byte[] encoding
                byte[] blocks3 = new byte[8 * (blocksOffset2 + blocksLen)];
                encoder.Encode(values, valuesOffset, blocks3, 8 * blocksOffset2, byteIterations);
                AssertEquals(msg, Special.LongBuffer.Wrap(blocks2), Special.ByteBuffer.Wrap(blocks3).AsLongBuffer());
                // test encoding from int[]
                if (bpv <= 32)
                {
                    byte[] blocks4 = new byte[blocks3.Length];
                    encoder.Encode(intValues, valuesOffset, blocks4, 8 * blocksOffset2, byteIterations);
                    AssertArrayEquals(msg, blocks3, blocks4);
                }
            }
        }
    }

    private static bool Equals(int[] ints, long[] longs)
    {
        if (ints.Length != longs.Length)
        {
            return false;
        }

        for (int i = 0; i < ints.Length; ++i)
        {
            if ((ints[i] & 0xFFFFFFFFL) != longs[i])
            {
                return false;
            }
        }

        return true;
    }

    internal enum DataType
    {
        PACKED,
        DELTA_PACKED,
        MONOTONIC
    }

    public virtual void TestPackedLongValuesOnZeros()
    {
        // Make sure that when all values are the same, they use 0 bits per value
        int pageSize = 1 << TestUtil.NextInt(Random(), 6, 20);
        float acceptableOverheadRatio = Random().NextFloat();
        AssertEquals(PackedLongValues.PackedBuilder(pageSize, acceptableOverheadRatio).Add(0).Build().RamBytesUsed(), PackedLongValues.PackedBuilder(pageSize, acceptableOverheadRatio).Add(0).Add(0).Build().RamBytesUsed());
        long l = Random().NextLong();
        AssertEquals(PackedLongValues.DeltaPackedBuilder(pageSize, acceptableOverheadRatio).Add(l).Build().RamBytesUsed(), PackedLongValues.DeltaPackedBuilder(pageSize, acceptableOverheadRatio).Add(l).Add(l).Build().RamBytesUsed());
        long avg = Random().NextInt(100);
        AssertEquals(PackedLongValues.MonotonicBuilder(pageSize, acceptableOverheadRatio).Add(l).Add(l + avg).Build().RamBytesUsed(), PackedLongValues.MonotonicBuilder(pageSize, acceptableOverheadRatio).Add(l).Add(l + avg).Add(l + 2 * avg).Build().RamBytesUsed());
    }

    private sealed class IgnoreNullReaderSingletonAccumulator : RamUsageTester.Accumulator
    {
        public override long AccumulateObject(object o, long shallowSize, IDictionary<System.Reflection.FieldInfo, object> fieldValues, ICollection<object> queue)
        {
            if (o == PackedInts.NullReader.ForCount(PackedLongValues.DEFAULT_PAGE_SIZE))
            {
                return 0;
            }

            return base.AccumulateObject(o, shallowSize, fieldValues, queue);
        }
    }

    public virtual void TestPackedLongValues()
    {
        long[] arr = new long[RandomNumbers.RandomIntBetween(Random(), 1, TEST_NIGHTLY ? 1000000 : 10000)];
        float[] ratioOptions = new float[]
        {
            PackedInts.DEFAULT,
            PackedInts.COMPACT,
            PackedInts.FAST
        };
        foreach (int bpv in new int[]
        {
            0,
            1,
            63,
            64,
            RandomNumbers.RandomIntBetween(Random(), 2, 62)
        }

        )
        {
            foreach (DataType dataType in Enum.GetValues<DataType>())
            {
                int pageSize = 1 << TestUtil.NextInt(Random(), 6, 20);
                float acceptableOverheadRatio = ratioOptions[TestUtil.NextInt(Random(), 0, ratioOptions.Length - 1)];
                PackedLongValues.Builder buf;
                int inc;
                switch (dataType)
                {
                    case DataType.PACKED:
                        buf = PackedLongValues.PackedBuilder(pageSize, acceptableOverheadRatio);
                        inc = 0;
                        break;
                    case DataType.DELTA_PACKED:
                        buf = PackedLongValues.DeltaPackedBuilder(pageSize, acceptableOverheadRatio);
                        inc = 0;
                        break;
                    case DataType.MONOTONIC:
                        buf = PackedLongValues.MonotonicBuilder(pageSize, acceptableOverheadRatio);
                        inc = TestUtil.NextInt(Random(), -1000, 1000);
                        break;
                    default:
                        throw new Exception("added a type and forgot to add it here?");
                        break;
                }

                if (bpv == 0)
                {
                    arr[0] = Random().NextLong();
                    for (int i = 1; i < arr.Length; ++i)
                    {
                        arr[i] = arr[i - 1] + inc;
                    }
                }
                else if (bpv == 64)
                {
                    for (int i = 0; i < arr.Length; ++i)
                    {
                        arr[i] = Random().NextLong();
                    }
                }
                else
                {
                    long minValue = TestUtil.NextLong(Random(), long.MinValue, long.MaxValue - PackedInts.MaxValue(bpv));
                    for (int i = 0; i < arr.Length; ++i)
                    {
                        arr[i] = minValue + inc * i + Random().NextLong() & PackedInts.MaxValue(bpv); // _TestUtil.nextLong is too slow
                    }
                }

                for (int i = 0; i < arr.Length; ++i)
                {
                    buf.Add(arr[i]);
                    if (Rarely() && !TEST_NIGHTLY)
                    {
                        long subexpectedBytesUsed = RamUsageTester.RamUsed(buf, new IgnoreNullReaderSingletonAccumulator());
                        long subcomputedBytesUsed = buf.RamBytesUsed();
                        AssertEquals(subexpectedBytesUsed, subcomputedBytesUsed);
                    }
                }

                AssertEquals(arr.Length, buf.Size());
                PackedLongValues values = buf.Build();
                ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
                {
                    buf.Add(Random().NextLong());
                }));
                AssertEquals(arr.Length, values.Size());
                for (int i = 0; i < arr.Length; ++i)
                {
                    AssertEquals(arr[i], values[i]);
                }

                PackedLongValues.Iterator it = values.GetEnumerator();
                for (int i = 0; i < arr.Length; ++i)
                {
                    if (Random().NextBoolean())
                    {
                        AssertTrue(it.HasNext());
                    }

                    AssertEquals(arr[i], it.Next());
                }

                AssertFalse(it.HasNext());
                long expectedBytesUsed = RamUsageTester.RamUsed(values, new IgnoreNullReaderSingletonAccumulator());
                long computedBytesUsed = values.RamBytesUsed();
                AssertEquals(expectedBytesUsed, computedBytesUsed);
            }
        }
    }

    public virtual void TestPackedLongValuesAddRepeat()
    {
        foreach (DataType dataType in Enum.GetValues<DataType>())
        {
            int pageSize = 1 << TestUtil.NextInt(Random(), 6, 12);
            float acceptableOverheadRatio = Random().NextFloat();
            PackedLongValues.Builder buf;
            switch (dataType)
            {
                case DataType.PACKED:
                    buf = PackedLongValues.PackedBuilder(pageSize, acceptableOverheadRatio);
                    break;
                case DataType.DELTA_PACKED:
                    buf = PackedLongValues.DeltaPackedBuilder(pageSize, acceptableOverheadRatio);
                    break;
                case DataType.MONOTONIC:
                    buf = PackedLongValues.MonotonicBuilder(pageSize, acceptableOverheadRatio);
                    break;
                default:
                    throw new Exception("added a type and forgot to add it here?");
                    break;
            }

            IList<long> expected = new List<long>();
            int numOps = AtLeast(20);
            for (int op = 0; op < numOps; ++op)
            {
                switch (Random().NextInt(3))
                {
                    case 0:
                        long single = Random().NextLong();
                        buf.Add(single);
                        expected.Add(single);
                        break;
                    case 1:
                        // count == 0 must be a no-op.
                        buf.Add(Random().NextLong(), 0);
                        break;
                    default:
                        long value = Random().NextLong();
                        int count = TestUtil.NextInt(Random(), 1, pageSize * 3);
                        buf.Add(value, count);
                        for (int i = 0; i < count; ++i)
                        {
                            expected.Add(value);
                        }

                        break;
                }

                AssertEquals(expected.Count, buf.Size());
            }

            PackedLongValues values = buf.Build();
            AssertEquals(expected.Count, values.Size());
            for (int i = 0; i < expected.Count; ++i)
            {
                AssertEquals((long)(expected[i]), values[i]);
            }

            PackedLongValues.Iterator it = values.GetEnumerator();
            for (int i = 0; i < expected.Count; ++i)
            {
                AssertTrue(it.HasNext());
                AssertEquals((long)(expected[i]), it.Next());
            }

            AssertFalse(it.HasNext());
            ExpectThrows(typeof(InvalidOperationException), (() => buf.Add(Random().NextLong(), 5)));
        }
    }

    public virtual void TestPackedInputOutput()
    {
        long[] longs = new long[Random().NextInt(8192)];
        int[] bitsPerValues = new int[longs.Length];
        bool[] skip = new bool[longs.Length];
        for (int i = 0; i < longs.Length; ++i)
        {
            int bpv = RandomNumbers.RandomIntBetween(Random(), 1, 64);
            bitsPerValues[i] = Random().NextBoolean() ? bpv : TestUtil.NextInt(Random(), bpv, 64);
            if (bpv == 64)
            {
                longs[i] = Random().NextLong();
            }
            else
            {
                longs[i] = TestUtil.NextLong(Random(), 0, PackedInts.MaxValue(bpv));
            }

            skip[i] = Rarely();
        }

        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput @out = dir.CreateOutput("out.bin", IOContext.DEFAULT);
        PackedDataOutput pout = new PackedDataOutput(@out);
        long totalBits = 0;
        for (int i = 0; i < longs.Length; ++i)
        {
            pout.WriteLong(longs[i], bitsPerValues[i]);
            totalBits += bitsPerValues[i];
            if (skip[i])
            {
                pout.Flush();
                totalBits = 8 * (long)(Math.Ceiling((double)(totalBits) / 8));
            }
        }

        pout.Flush();
        AssertEquals((long)(Math.Ceiling((double)(totalBits) / 8)), @out.GetFilePointer());
        @out.Dispose();
        IndexInput @in = dir.OpenInput("out.bin", IOContext.READONCE);
        PackedDataInput pin = new PackedDataInput(@in);
        for (int i = 0; i < longs.Length; ++i)
        {
            AssertEquals("" + i, longs[i], pin.ReadLong(bitsPerValues[i]));
            if (skip[i])
            {
                pin.SkipToNextByte();
            }
        }

        AssertEquals((long)(Math.Ceiling((double)(totalBits) / 8)), @in.GetFilePointer());
        @in.Dispose();
        dir.Dispose();
    }

    public virtual void TestBlockPackedReaderWriter()
    {
        Random random = Random();
        int iters = AtLeast(2);
        for (int iter = 0; iter < iters; ++iter)
        {
            int blockSize = 1 << TestUtil.NextInt(random, 6, 18);
            int valueCount;
            if (TEST_NIGHTLY)
            {
                valueCount = random.NextInt(1 << 18);
            }
            else
            {
                valueCount = random.NextInt(1 << 15);
            }

            long[] values = new long[valueCount];
            long minValue = 0;
            int bpv = 0;
            for (int subi = 0; subi < valueCount; ++subi)
            {
                if (subi % blockSize == 0)
                {
                    minValue = Rarely(random) ? random.NextInt(256) : Rarely(random) ? -5 : random.NextLong();
                    bpv = random.NextInt(65);
                }

                if (bpv == 0)
                {
                    values[subi] = minValue;
                }
                else if (bpv == 64)
                {
                    values[subi] = random.NextLong();
                }
                else
                {
                    values[subi] = minValue + TestUtil.NextLong(random, 0, (1L << bpv) - 1);
                }
            }

            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Store.IndexOutput @out = dir.CreateOutput("out.bin", IOContext.DEFAULT);
            BlockPackedWriter writer = new BlockPackedWriter(@out, blockSize);
            for (int subi = 0; subi < valueCount; ++subi)
            {
                AssertEquals(subi, writer.Ord());
                writer.Add(values[subi]);
            }

            AssertEquals(valueCount, writer.Ord());
            writer.Finish();
            AssertEquals(valueCount, writer.Ord());
            long fp = @out.GetFilePointer();
            @out.Dispose();
            IndexInput in1 = dir.OpenInput("out.bin", IOContext.DEFAULT);
            byte[] buf = new byte[(int)(fp)];
            in1.ReadBytes(buf, 0, (int)(fp));
            in1.Seek(0L);
            ByteArrayDataInput in2 = new ByteArrayDataInput(buf);
            Lucene.Store.DataInput @in = random.NextBoolean() ? in1 : in2;
            BlockPackedReaderIterator it = new BlockPackedReaderIterator(@in, PackedInts.VERSION_CURRENT, blockSize, valueCount);
            for (int subi = 0; subi < valueCount;)
            {
                if (random.NextBoolean())
                {
                    AssertEquals("" + subi, values[subi], it.Next());
                    ++subi;
                }
                else
                {
                    LongsRef nextValues = it.Next(TestUtil.NextInt(random, 1, 1024));
                    for (int j = 0; j < nextValues.length; ++j)
                    {
                        AssertEquals("" + (subi + j), values[subi + j], nextValues.longs[nextValues.offset + j]);
                    }

                    subi += nextValues.length;
                }

                AssertEquals(subi, it.Ord());
            }

            AssertEquals(fp, @in is ByteArrayDataInput ? ((ByteArrayDataInput)(@in)).GetPosition() : ((IndexInput)(@in)).GetFilePointer());
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                it.Next();
            }));
            if (@in is ByteArrayDataInput)
            {
                ((ByteArrayDataInput)(@in)).SetPosition(0);
            }
            else
            {
                ((IndexInput)(@in)).Seek(0L);
            }

            BlockPackedReaderIterator it2 = new BlockPackedReaderIterator(@in, PackedInts.VERSION_CURRENT, blockSize, valueCount);
            int i = 0;
            while (true)
            {
                int skip = TestUtil.NextInt(random, 0, valueCount - i);
                it2.Skip(skip);
                i += skip;
                AssertEquals(i, it2.Ord());
                if (i == valueCount)
                {
                    break;
                }
                else
                {
                    AssertEquals(values[i], it2.Next());
                    ++i;
                }
            }

            AssertEquals(fp, @in is ByteArrayDataInput ? ((ByteArrayDataInput)(@in)).GetPosition() : ((IndexInput)(@in)).GetFilePointer());
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                it2.Skip(1);
            }));
            in1.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMonotonicBlockPackedReaderWriter()
    {
        var random = NonAssertingRandom(Random());
        int iters = AtLeast(2);
        for (int iter = 0; iter < iters; ++iter)
        {
            int blockSize = 1 << TestUtil.NextInt(random, 6, 18);
            int valueCount = random.NextInt(1 << 18);
            long[] values = new long[valueCount];
            if (valueCount > 0)
            {
                values[0] = random.NextBoolean() ? random.NextInt(10) : random.NextInt(int.MaxValue);
                int maxDelta = random.NextInt(64);
                for (int i = 1; i < valueCount; ++i)
                {
                    if (random.NextDouble() < 0.1D)
                    {
                        maxDelta = random.NextInt(64);
                    }

                    values[i] = Math.Max(0, values[i - 1] + TestUtil.NextInt(random, -16, maxDelta));
                }
            }

            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Store.IndexOutput @out = dir.CreateOutput("out.bin", IOContext.DEFAULT);
            MonotonicBlockPackedWriter writer = new MonotonicBlockPackedWriter(@out, blockSize);
            for (int i = 0; i < valueCount; ++i)
            {
                AssertEquals(i, writer.Ord());
                writer.Add(values[i]);
            }

            AssertEquals(valueCount, writer.Ord());
            writer.Finish();
            AssertEquals(valueCount, writer.Ord());
            long fp = @out.GetFilePointer();
            @out.Dispose();
            IndexInput @in = dir.OpenInput("out.bin", IOContext.DEFAULT);
            MonotonicBlockPackedReader reader = MonotonicBlockPackedReader.Of(@in, PackedInts.VERSION_CURRENT, blockSize, valueCount);
            AssertEquals(fp, @in.GetFilePointer());
            for (int i = 0; i < valueCount; ++i)
            {
                AssertEquals("i=" + i, values[i], reader[i]);
            }

            @in.Dispose();
            dir.Dispose();
        }
    }

    [Nightly]
    public virtual void TestBlockReaderOverflow()
    {
        long valueCount = TestUtil.NextLong(Random(), 1L + int.MaxValue, (long)(int.MaxValue) * 2);
        int blockSize = 1 << TestUtil.NextInt(Random(), 20, 22);
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.IndexOutput @out = dir.CreateOutput("out.bin", IOContext.DEFAULT);
        BlockPackedWriter writer = new BlockPackedWriter(@out, blockSize);
        long value = Random().NextInt() & 0xFFFFFFFFL;
        long valueOffset = TestUtil.NextLong(Random(), 0, valueCount - 1);
        for (long i = 0; i < valueCount;)
        {
            AssertEquals(i, writer.Ord());
            if ((i & (blockSize - 1)) == 0 && (i + blockSize < valueOffset || i > valueOffset && i + blockSize < valueCount))
            {
                writer.AddBlockOfZeros();
                i += blockSize;
            }
            else if (i == valueOffset)
            {
                writer.Add(value);
                ++i;
            }
            else
            {
                writer.Add(0);
                ++i;
            }
        }

        writer.Finish();
        @out.Dispose();
        IndexInput @in = dir.OpenInput("out.bin", IOContext.DEFAULT);
        BlockPackedReaderIterator it = new BlockPackedReaderIterator(@in, PackedInts.VERSION_CURRENT, blockSize, valueCount);
        it.Skip(valueOffset);
        AssertEquals(value, it.Next());
        @in.Dispose();
        dir.Dispose();
    }
}
