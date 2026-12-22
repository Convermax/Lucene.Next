using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;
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
public abstract class BaseDirectoryTestCase : LuceneTestCase
{
    /// <summary>
    /// A subclass returns the Directory to be tested; if it's an FS-based directory it should point to
    /// the specified path, else it can ignore it.
    /// </summary>
    protected abstract Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path);
    public virtual void TestCopyFrom()
    {
        using (Lucene.Store.Directory source = GetDirectory(CreateTempDir("testCopy")))
        using (Lucene.Store.Directory dest = NewDirectory())
        {
            RunCopyFrom(source, dest);
        }

        using (Lucene.Store.Directory source = NewDirectory())
        using (Lucene.Store.Directory dest = GetDirectory(CreateTempDir("testCopyDestination")))
        {
            RunCopyFrom(source, dest);
        }
    }

    private void RunCopyFrom(Lucene.Store.Directory source, Lucene.Store.Directory dest)
    {
        Lucene.Store.IndexOutput output = source.CreateOutput("foobar", NewIOContext(Random()));
        byte[] bytes = RandomBytes.RandomBytesOfLength(Random(), 20000);
        output.WriteBytes(bytes, bytes.Length);
        output.Dispose();
        dest.CopyFrom(source, "foobar", "foobaz", NewIOContext(Random()));
        AssertTrue(SlowFileExists(dest, "foobaz"));
        IndexInput input = dest.OpenInput("foobaz", NewIOContext(Random()));
        byte[] bytes2 = new byte[bytes.Length];
        input.ReadBytes(bytes2, 0, bytes2.Length);
        input.Dispose();
        AssertArrayEquals(bytes, bytes2);
    }

    public virtual void TestRename()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testRename")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("foobar", NewIOContext(Random()));
            int numBytes = Random().NextInt(20000);
            byte[] bytes = new byte[numBytes];
            Random().NextBytes(bytes);
            output.WriteBytes(bytes, bytes.Length);
            output.Dispose();
            dir.Rename("foobar", "foobaz");
            IndexInput input = dir.OpenInput("foobaz", NewIOContext(Random()));
            byte[] bytes2 = new byte[numBytes];
            input.ReadBytes(bytes2, 0, bytes2.Length);
            AssertEquals(input.Length(), numBytes);
            input.Dispose();
            AssertArrayEquals(bytes, bytes2);
        }
    }

    public virtual void TestDeleteFile()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testDeleteFile")))
        {
            string file = "foo.txt";
            AssertThat(dir.ListAll(), Not(HasItemInArray(file)));
            dir.CreateOutput("foo.txt", IOContext.DEFAULT).Dispose();
            AssertThat(dir.ListAll(), HasItemInArray(file));
            dir.DeleteFile("foo.txt");
            AssertThat(dir.ListAll(), Not(HasItemInArray(file)));
            ExpectThrowsAnyOf(DummyArrays.AsList(typeof(System.IO.FileNotFoundException), typeof(FileNotFoundException)), (() =>
            {
                dir.DeleteFile("foo.txt");
            }));
        }
    }

    public virtual void TestByte()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testByte")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("byte", NewIOContext(Random()));
            output.WriteByte((byte)(128));
            output.Dispose();
            IndexInput input = dir.OpenInput("byte", NewIOContext(Random()));
            AssertEquals(1, input.Length());
            AssertEquals((byte)(128), input.ReadByte());
            input.Dispose();
        }
    }

    public virtual void TestShort()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testShort")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("short", NewIOContext(Random()));
            output.WriteShort((short)(-20));
            output.Dispose();
            IndexInput input = dir.OpenInput("short", NewIOContext(Random()));
            AssertEquals(2, input.Length());
            AssertEquals((short)(-20), input.ReadShort());
            input.Dispose();
        }
    }

    public virtual void TestInt()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testInt")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("int", NewIOContext(Random()));
            output.WriteInt(-500);
            output.Dispose();
            IndexInput input = dir.OpenInput("int", NewIOContext(Random()));
            AssertEquals(4, input.Length());
            AssertEquals(-500, input.ReadInt());
            input.Dispose();
        }
    }

    public virtual void TestLong()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testLong")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("long", NewIOContext(Random()));
            output.WriteLong(-5000);
            output.Dispose();
            IndexInput input = dir.OpenInput("long", NewIOContext(Random()));
            AssertEquals(8, input.Length());
            AssertEquals(-5000L, input.ReadLong());
            input.Dispose();
        }
    }

    public virtual void TestAlignedLittleEndianLongs()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testAlignedLittleEndianLongs")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("littleEndianLongs", NewIOContext(Random())))
            {
                @out.WriteLong(3L);
                @out.WriteLong(long.MaxValue);
                @out.WriteLong(-3L);
            }

            using (IndexInput input = dir.OpenInput("littleEndianLongs", NewIOContext(Random())))
            {
                AssertEquals(24, input.Length());
                long[] l = new long[4];
                input.ReadLongs(l, 1, 3);
                AssertArrayEquals(new long[] { 0L, 3L, long.MaxValue, -3L }, l);
                AssertEquals(24, input.GetFilePointer());
            }
        }
    }

    public virtual void TestUnalignedLittleEndianLongs()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testUnalignedLittleEndianLongs")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("littleEndianLongs", NewIOContext(Random())))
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

    public virtual void TestLittleEndianLongsUnderflow()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testLittleEndianLongsUnderflow")))
        {
            int offset = Random().NextInt(8);
            int length = TestUtil.NextInt(Random(), 1, 16);
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("littleEndianLongs", NewIOContext(Random())))
            {
                byte[] b = new byte[offset + length * sizeof(long)  - TestUtil.NextInt(Random(), 1, sizeof(long) )];
                Random().NextBytes(b);
                @out.WriteBytes(b, b.Length);
            }

            using (IndexInput input = dir.OpenInput("littleEndianLongs", NewIOContext(Random())))
            {
                input.Seek(offset);
                ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => input.ReadLongs(new long[length], 0, length)));
            }
        }
    }

    public virtual void TestAlignedInts()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testAlignedInts")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("Ints", NewIOContext(Random())))
            {
                @out.WriteInt(3);
                @out.WriteInt(int.MaxValue);
                @out.WriteInt(-3);
            }

            using (IndexInput input = dir.OpenInput("Ints", NewIOContext(Random())))
            {
                AssertEquals(12, input.Length());
                int[] i = new int[4];
                input.ReadInts(i, 1, 3);
                AssertArrayEquals(new int[] { 0, 3, int.MaxValue, -3 }, i);
                AssertEquals(12, input.GetFilePointer());
            }
        }
    }

    public virtual void TestUnalignedInts()
    {
        int padding = Random().NextInt(3) + 1;
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testUnalignedInts")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("Ints", NewIOContext(Random())))
            {
                for (int i = 0; i < padding; i++)
                {
                    @out.WriteByte((byte)(2));
                }

                @out.WriteInt(3);
                @out.WriteInt(int.MaxValue);
                @out.WriteInt(-3);
            }

            using (IndexInput input = dir.OpenInput("Ints", NewIOContext(Random())))
            {
                AssertEquals(12 + padding, input.Length());
                for (int iiter = 0; iiter < padding; iiter++)
                {
                    AssertEquals(2, input.ReadByte());
                }

                int[] i = new int[4];
                input.ReadInts(i, 1, 3);
                AssertArrayEquals(new int[] { 0, 3, int.MaxValue, -3 }, i);
                AssertEquals(12 + padding, input.GetFilePointer());
            }
        }
    }

    public virtual void TestIntsUnderflow()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testIntsUnderflow")))
        {
            int offset = Random().NextInt(4);
            int length = TestUtil.NextInt(Random(), 1, 16);
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("Ints", NewIOContext(Random())))
            {
                byte[] b = new byte[offset + length * sizeof(int) - TestUtil.NextInt(Random(), 1, sizeof(int))];
                Random().NextBytes(b);
                @out.WriteBytes(b, b.Length);
            }

            using (IndexInput input = dir.OpenInput("Ints", NewIOContext(Random())))
            {
                input.Seek(offset);
                ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => input.ReadInts(new int[length], 0, length)));
            }
        }
    }

    public virtual void TestAlignedFloats()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testAlignedFloats")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("Floats", NewIOContext(Random())))
            {
                @out.WriteInt(FloatUtils.FloatToIntBits(3F));
                @out.WriteInt(FloatUtils.FloatToIntBits(float.MaxValue));
                @out.WriteInt(FloatUtils.FloatToIntBits(-3F));
            }

            using (IndexInput input = dir.OpenInput("Floats", NewIOContext(Random())))
            {
                AssertEquals(12, input.Length());
                float[] ff = new float[4];
                input.ReadFloats(ff, 1, 3);
                AssertArrayEquals(new float[] { 0, 3F, float.MaxValue, -3F }, ff, 0);
                AssertEquals(12, input.GetFilePointer());
            }
        }
    }

    public virtual void TestUnalignedFloats()
    {
        int padding = Random().NextInt(3) + 1;
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testUnalignedFloats")))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("Floats", NewIOContext(Random())))
            {
                for (int i = 0; i < padding; i++)
                {
                    @out.WriteByte((byte)(2));
                }

                @out.WriteInt(FloatUtils.FloatToIntBits(3F));
                @out.WriteInt(FloatUtils.FloatToIntBits(float.MaxValue));
                @out.WriteInt(FloatUtils.FloatToIntBits(-3F));
            }

            using (IndexInput input = dir.OpenInput("Floats", NewIOContext(Random())))
            {
                AssertEquals(12 + padding, input.Length());
                for (int i = 0; i < padding; i++)
                {
                    AssertEquals(2, input.ReadByte());
                }

                float[] ff = new float[4];
                input.ReadFloats(ff, 1, 3);
                AssertArrayEquals(new float[] { 0, 3F, float.MaxValue, -3F }, ff, 0);
                AssertEquals(12 + padding, input.GetFilePointer());
            }
        }
    }

    public virtual void TestFloatsUnderflow()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testFloatsUnderflow")))
        {
            int offset = Random().NextInt(4);
            int length = TestUtil.NextInt(Random(), 1, 16);
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("Floats", NewIOContext(Random())))
            {
                byte[] b = new byte[offset + length * sizeof(float) - TestUtil.NextInt(Random(), 1, sizeof(float))];
                Random().NextBytes(b);
                @out.WriteBytes(b, b.Length);
            }

            using (IndexInput input = dir.OpenInput("Floats", NewIOContext(Random())))
            {
                input.Seek(offset);
                ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => input.ReadFloats(new float[length], 0, length)));
            }
        }
    }

    public virtual void TestString()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testString")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("string", NewIOContext(Random()));
            output.WriteString("hello!");
            output.Dispose();
            IndexInput input = dir.OpenInput("string", NewIOContext(Random()));
            AssertEquals("hello!", input.ReadString());
            AssertEquals(7, input.Length());
            input.Dispose();
        }
    }

    public virtual void TestVInt()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testVInt")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("vint", NewIOContext(Random()));
            output.WriteVInt(500);
            output.Dispose();
            IndexInput input = dir.OpenInput("vint", NewIOContext(Random()));
            AssertEquals(2, input.Length());
            AssertEquals(500, input.ReadVInt());
            input.Dispose();
        }
    }

    public virtual void TestVLong()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testVLong")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("vlong", NewIOContext(Random()));
            output.WriteVLong(long.MaxValue);
            output.Dispose();
            IndexInput input = dir.OpenInput("vlong", NewIOContext(Random()));
            AssertEquals(9, input.Length());
            AssertEquals(long.MaxValue, input.ReadVLong());
            input.Dispose();
        }
    }

    public virtual void TestZInt()
    {
        int[] ints = new int[Random().NextInt(10)];
        for (int i = 0; i < ints.Length; ++i)
        {
            switch (Random().NextInt(3))
            {
                case 0:
                    ints[i] = Random().NextInt();
                    break;
                case 1:
                    ints[i] = Random().NextBoolean() ? int.MinValue : int.MaxValue;
                    break;
                case 2:
                    ints[i] = (Random().NextBoolean() ? -1 : 1) * Random().NextInt(1024);
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }

        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testZInt")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("zint", NewIOContext(Random()));
            foreach (int i in ints)
            {
                output.WriteZInt(i);
            }

            output.Dispose();
            IndexInput input = dir.OpenInput("zint", NewIOContext(Random()));
            foreach (int i in ints)
            {
                AssertEquals(i, input.ReadZInt());
            }

            AssertEquals(input.Length(), input.GetFilePointer());
            input.Dispose();
        }
    }

    public virtual void TestZLong()
    {
        long[] longs = new long[Random().NextInt(10)];
        for (int i = 0; i < longs.Length; ++i)
        {
            switch (Random().NextInt(3))
            {
                case 0:
                    longs[i] = Random().NextLong();
                    break;
                case 1:
                    longs[i] = Random().NextBoolean() ? long.MinValue : long.MaxValue;
                    break;
                case 2:
                    longs[i] = (Random().NextBoolean() ? -1 : 1) * (long)(Random().NextInt(1024));
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }

        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testZLong")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("zlong", NewIOContext(Random()));
            foreach (long l in longs)
            {
                output.WriteZLong(l);
            }

            output.Dispose();
            IndexInput input = dir.OpenInput("zlong", NewIOContext(Random()));
            foreach (long l in longs)
            {
                AssertEquals(l, input.ReadZLong());
            }

            AssertEquals(input.Length(), input.GetFilePointer());
            input.Dispose();
        }
    }

    public virtual void TestSetOfStrings()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSetOfStrings")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("stringset", NewIOContext(Random()));
            output.WriteSetOfStrings(AsSet("test1", "test2"));
            output.WriteSetOfStrings(Collections.EmptySet<string>());
            output.WriteSetOfStrings(AsSet("test3"));
            output.Dispose();
            IndexInput input = dir.OpenInput("stringset", NewIOContext(Random()));
            ISet<string> set1 = input.ReadSetOfStrings();
            AssertEquals(AsSet("test1", "test2"), set1);
            // set should be immutable
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
            {
                set1.Add("bogus");
            }));
            ISet<string> set2 = input.ReadSetOfStrings();
            AssertEquals(Collections.EmptySet<string>(), set2);
            // set should be immutable
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
            {
                set2.Add("bogus");
            }));
            ISet<string> set3 = input.ReadSetOfStrings();
            AssertEquals(Collections.Singleton("test3"), set3);
            // set should be immutable
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
            {
                set3.Add("bogus");
            }));
            AssertEquals(input.Length(), input.GetFilePointer());
            input.Dispose();
        }
    }

    public virtual void TestMapOfStrings()
    {
        Dictionary<string, string> m = new Dictionary<string, string>();
        m.Put("test1", "value1");
        m.Put("test2", "value2");
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testMapOfStrings")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("stringmap", NewIOContext(Random()));
            output.WriteMapOfStrings(m);
            output.WriteMapOfStrings(Collections.EmptyMap<string, string>());
            output.WriteMapOfStrings(Collections.SingletonMap("key", "value"));
            output.Dispose();
            IndexInput input = dir.OpenInput("stringmap", NewIOContext(Random()));
            IDictionary<string, string> map1 = input.ReadMapOfStrings();
            AssertEquals(m, map1);
            // map should be immutable
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
            {
                map1.Put("bogus1", "bogus2");
            }));
            IDictionary<string, string> map2 = input.ReadMapOfStrings();
            AssertEquals(Collections.EmptyMap<string, string>(), map2);
            // map should be immutable
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
            {
                map2.Put("bogus1", "bogus2");
            }));
            IDictionary<string, string> map3 = input.ReadMapOfStrings();
            AssertEquals(Collections.SingletonMap("key", "value"), map3);
            // map should be immutable
            ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
            {
                map3.Put("bogus1", "bogus2");
            }));
            AssertEquals(input.Length(), input.GetFilePointer());
            input.Dispose();
        }
    }

    // TODO: fold in some of the testing of o.a.l.index.TestIndexInput in here!
    public virtual void TestChecksum()
    {
        CRC32 expected = new CRC32();
        int numBytes = Random().NextInt(20000);
        byte[] bytes = new byte[numBytes];
        Random().NextBytes(bytes);
        expected.Update(bytes);
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testChecksum")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("checksum", NewIOContext(Random()));
            output.WriteBytes(bytes, 0, bytes.Length);
            output.Dispose();
            Lucene.Store.ChecksumIndexInput input = dir.OpenChecksumInput("checksum");
            input.SkipBytes(numBytes);
            AssertEquals(expected.GetValue(), input.GetChecksum());
            input.Dispose();
        }
    }

    /// <summary>
    /// Make sure directory throws AlreadyClosedException if you try to createOutput after closing.
    /// </summary>
    public virtual void TestDetectClose()
    {
        Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testDetectClose"));
        dir.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            dir.CreateOutput("test", NewIOContext(Random()));
        }));
    }

    public virtual void TestThreadSafetyInListAll()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testThreadSafety")))
        {
            if (dir is BaseDirectoryWrapper)
            {
                // we are not making a real index, just writing, reading files.
                ((BaseDirectoryWrapper)(dir)).SetCheckIndexOnClose(false);
            }

            if (dir is MockDirectoryWrapper)
            {
                // makes this test really slow
                ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
            }

            AtomicBoolean stop = new AtomicBoolean();
            ThreadWrapper writer = new ThreadWrapper((() =>
            {
                try
                {
                    for (int i = 0, max = RandomizedTest.RandomIntBetween(100, 200); i < max; i++)
                    {
                        string fileName = "file-" + i;
                        using (Lucene.Store.IndexOutput output = dir.CreateOutput(fileName, NewIOContext(Random())))
                        {
                            if (!(output != null))
                                throw new InvalidOperationException("output!=null");
                            // Add some lags so that the other thread can read the content of the
                            // directory.
                            Thread.Yield();
                        }

                        AssertTrue(SlowFileExists(dir, fileName));
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw;
                }
                finally
                {
                    stop.Set(true);
                }
            }));
            ThreadWrapper reader = new ThreadWrapper((() =>
            {
                try
                {
                    Random rnd = new Random(RandomizedTest.RandomInt());
                    while (!stop.Get())
                    {
                        string[] files = DummyArrays.Stream(dir.ListAll()).Filter(((name) => !ExtrasFS.IsExtra(name))).ToArray();
                        if (files.Length > 0)
                        {
                            do
                            {
                                string file = RandomPicks.RandomFrom(rnd, files);
                                try
                                {
                                    using (IndexInput input = dir.OpenInput(file, NewIOContext(Random())))
                                    {
                                        // Just open, nothing else.
                                        if (!(input != null))
                                            throw new InvalidOperationException("input!=null");
                                    }
                                }
                                catch (UnauthorizedAccessException _)
                                {
                                }
                                catch (System.IO.IOException oe)
                                {
                                    throw;
                                }
                            }
                            while (rnd.NextInt(3) != 0); // Sometimes break and list files again.
                        }
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw;
                }
            }));
            reader.Start();
            writer.Start();
            writer.Join();
            reader.Join();
        }
    }

    /// <summary>
    /// LUCENE-1468: once we create an output, we should see it in the dir listing.
    /// </summary>
    public virtual void TestFileExistsInListAfterCreated()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testFileExistsInListAfterCreated")))
        {
            string name = "file";
            dir.CreateOutput(name, NewIOContext(Random())).Dispose();
            AssertTrue(SlowFileExists(dir, name));
            AssertThat(dir.ListAll(), HasItemInArray(name));
        }
    }

    // LUCENE-2852
    public virtual void TestSeekToEOFThenBack()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekToEOFThenBack")))
        {
            int bufferLength = 1024;
            Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random()));
            byte[] bytes = new byte[3 * bufferLength];
            o.WriteBytes(bytes, 0, bytes.Length);
            o.Dispose();
            IndexInput i = dir.OpenInput("out", NewIOContext(Random()));
            i.Seek(2L * bufferLength - 1);
            i.Seek(3L * bufferLength);
            i.Seek(bufferLength);
            i.ReadBytes(bytes, 0, 2 * bufferLength);
            i.Dispose();
        }
    }

    // LUCENE-1196
    public virtual void TestIllegalEOF()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testIllegalEOF")))
        {
            Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random()));
            byte[] b = new byte[1024];
            o.WriteBytes(b, 0, 1024);
            o.Dispose();
            IndexInput i = dir.OpenInput("out", NewIOContext(Random()));
            i.Seek(1024);
            i.Dispose();
        }
    }

    public virtual void TestSeekPastEOF()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekPastEOF")))
        {
            Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random()));
            int len = Random().NextInt(2048);
            byte[] b = new byte[len];
            o.WriteBytes(b, 0, len);
            o.Dispose();
            IndexInput i = dir.OpenInput("out", NewIOContext(Random()));
            // Seeking past EOF should always throw EOFException
            ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() => i.Seek(len + RandomizedTest.RandomIntBetween(1, 2048))));
            // Seeking exactly to EOF should never throw any exception.
            i.Seek(len);
            // But any read following the seek(len) should throw an EOFException.
            ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException),()=> i.ReadByte());
            ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
            {
                i.ReadBytes(new byte[1], 0, 1);
            }));
            i.Dispose();
        }
    }

    public virtual void TestSliceOutOfBounds()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSliceOutOfBounds")))
        {
            Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random()));
            int len = Random().NextInt(2040) + 8;
            byte[] b = new byte[len];
            o.WriteBytes(b, 0, len);
            o.Dispose();
            IndexInput i = dir.OpenInput("out", NewIOContext(Random()));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                i.Slice("slice1", 0, len + 1);
            }));
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                i.Slice("slice2", -1, len);
            }));
            IndexInput slice = i.Slice("slice3", 4, len / 2);
            ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                slice.Slice("slice3sub", 1, len / 2);
            }));
            ExpectThrows(typeof(ArgumentException), (() =>
            {
                i.Slice("slice4", long.MaxValue - 1, 10);
            }));
            i.Dispose();
        }
    }

    // LUCENE-3382 -- make sure we get exception if the directory really does not exist.
    public virtual void TestNoDir()
    {
        System.IO.FileSystemInfo tempDir = CreateTempDir("doesnotexist");
        IOUtils.Rm(tempDir);
        using (Lucene.Store.Directory dir = GetDirectory(tempDir))
        {
            ExpectThrowsAnyOf<FileNotFoundException>(DummyArrays.AsList(typeof(System.IO.FileNotFoundException), typeof(IndexNotFoundException)), (() =>
            {
                DirectoryReader.Open(dir);
            }));
        }
    }

    public virtual void TestCopyBytes()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testCopyBytes")))
        {
            Lucene.Store.IndexOutput @out = dir.CreateOutput("test", NewIOContext(Random()));
            byte[] bytes = new byte[TestUtil.NextInt(Random(), 1, 77777)];
            int size = TestUtil.NextInt(Random(), 1, 1777777);
            int upto = 0;
            int byteUpto = 0;
            while (upto < size)
            {
                bytes[byteUpto++] = Value(upto);
                upto++;
                if (byteUpto == bytes.Length)
                {
                    @out.WriteBytes(bytes, 0, bytes.Length);
                    byteUpto = 0;
                }
            }

            @out.WriteBytes(bytes, 0, byteUpto);
            AssertEquals(size, @out.GetFilePointer());
            @out.Dispose();
            AssertEquals(size, dir.FileLength("test"));
            // copy from test -> test2
            IndexInput @in = dir.OpenInput("test", NewIOContext(Random()));
            @out = dir.CreateOutput("test2", NewIOContext(Random()));
            upto = 0;
            while (upto < size)
            {
                if (Random().NextBoolean())
                {
                    @out.WriteByte(@in.ReadByte());
                    upto++;
                }
                else
                {
                    int chunk = Math.Min(TestUtil.NextInt(Random(), 1, bytes.Length), size - upto);
                    @out.CopyBytes(@in, chunk);
                    upto += chunk;
                }
            }

            AssertEquals(size, upto);
            @out.Dispose();
            @in.Dispose();
            // verify
            IndexInput in2 = dir.OpenInput("test2", NewIOContext(Random()));
            upto = 0;
            while (upto < size)
            {
                if (Random().NextBoolean())
                {
                    byte v = in2.ReadByte();
                    AssertEquals(Value(upto), v);
                    upto++;
                }
                else
                {
                    int limit = Math.Min(TestUtil.NextInt(Random(), 1, bytes.Length), size - upto);
                    in2.ReadBytes(bytes, 0, limit);
                    for (int byteIdx = 0; byteIdx < limit; byteIdx++)
                    {
                        AssertEquals(Value(upto), bytes[byteIdx]);
                        upto++;
                    }
                }
            }

            in2.Dispose();
            dir.DeleteFile("test");
            dir.DeleteFile("test2");
        }
    }

    private static byte Value(int idx)
    {
        return (byte)(((idx % 256) * (1 + (idx / 256))));
    }

    // LUCENE-3541
    public virtual void TestCopyBytesWithThreads()
    {
        using (Lucene.Store.Directory d = GetDirectory(CreateTempDir("testCopyBytesWithThreads")))
        {
            int headerLen = 100;
            byte[] data = RandomBytes.RandomBytesOfLengthBetween(Random(), headerLen + 1, 10000);
            Lucene.Store.IndexOutput output = d.CreateOutput("data", IOContext.DEFAULT);
            output.WriteBytes(data, 0, data.Length);
            output.Dispose();
            IndexInput input = d.OpenInput("data", IOContext.DEFAULT);
            Lucene.Store.IndexOutput outputHeader = d.CreateOutput("header", IOContext.DEFAULT);
            // copy our header
            outputHeader.CopyBytes(input, headerLen);
            outputHeader.Dispose();
            // now make N copies of the remaining bytes
            int threads = 10;
            CyclicBarrier start = new CyclicBarrier(threads);
            ThreadWrapper[] copies = IntStream.Range(0, threads).MapToObj(((i) =>
            {
                IndexInput src = input.Clone();
                ThreadWrapper t = new ThreadWrapper((() =>
                {
                    try
                    {
                        start.Await();
                        Lucene.Store.IndexOutput dst = d.CreateOutput("copy" + i, IOContext.DEFAULT);
                        dst.CopyBytes(src, src.Length() - headerLen);
                        dst.Dispose();
                    }
                    catch (Exception e)
                    {
                        throw new Exception(nameof(Exception), e);
                    }
                }));
                t.Start();
                return t;
            })).ToArray();
            foreach (ThreadWrapper t in copies)
            {
                t.Join();
            }

            for (int i = 0; i < threads; i++)
            {
                using (IndexInput copiedData = d.OpenInput("copy" + i, IOContext.DEFAULT))
                {
                    byte[] dataCopy = new byte[data.Length];
                    Array.Copy(data, 0, dataCopy, 0, headerLen);
                    copiedData.ReadBytes(dataCopy, headerLen, data.Length - headerLen);
                    AssertArrayEquals(data, dataCopy);
                }
            }

            input.Dispose();
        }
    }

    // this test backdoors the directory via the filesystem. so it must actually use the filesystem
    // TODO: somehow change this test to
    public virtual void TestFsyncDoesntCreateNewFiles()
    {
        System.IO.FileSystemInfo path = CreateTempDir("nocreate");
        using (Lucene.Store.Directory fsdir = GetDirectory(path))
        {
            // this test backdoors the directory via the filesystem. so it must be an FSDir (for now)
            // TODO: figure a way to test this better/clean it up. E.g. we should be testing for
            // FileSwitchDir,
            // if it's using two FSdirs and so on
            if (fsdir is FSDirectory == false)
            {
                AssumeTrue("test only works for FSDirectory subclasses", false);
                return;
            }

            // create a file
            Lucene.Store.IndexOutput @out = fsdir.CreateOutput("afile", NewIOContext(Random()));
            @out.WriteString("boo");
            @out.Dispose();
            // delete it in the file system.
            Files.Delete(path.Resolve("afile"));
            int fileCount = fsdir.ListAll().Length;
            // fsync it
            ExpectThrowsAnyOf<FileNotFoundException>(DummyArrays.AsList(typeof(FileNotFoundException), typeof(System.IO.FileNotFoundException)), (() =>
            {
                fsdir.Sync(Collections.Singleton("afile"));
            }));
            // no new files created
            AssertEquals(fileCount, fsdir.ListAll().Length);
        }
    }

    // random access APIs
    public virtual void TestRandomLong()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testLongs")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("longs", NewIOContext(Random()));
            int num = TestUtil.NextInt(Random(), 50, 700);
            long[] longs = new long[num];
            for (int i = 0; i < longs.Length; i++)
            {
                longs[i] = TestUtil.NextLong(Random(), long.MinValue, long.MaxValue);
                output.WriteLong(longs[i]);
            }

            output.Dispose();
            // slice
            IndexInput input = dir.OpenInput("longs", NewIOContext(Random()));
            RandomAccessInput slice = input.RandomAccessSlice(0, input.Length());
            AssertEquals(input.Length(), slice.Length());
            for (int i = 0; i < longs.Length; i++)
            {
                AssertEquals(longs[i], slice.ReadLong(i * 8L));
            }

            // subslices
            for (int i = 1; i < longs.Length; i++)
            {
                long offset = i * 8L;
                RandomAccessInput subslice = input.RandomAccessSlice(offset, input.Length() - offset);
                AssertEquals(input.Length() - offset, subslice.Length());
                for (int j = i; j < longs.Length; j++)
                {
                    AssertEquals(longs[j], subslice.ReadLong((j - i) * 8L));
                }
            }

            // with padding
            for (int i = 0; i < 7; i++)
            {
                string name = "longs-" + i;
                Lucene.Store.IndexOutput o = dir.CreateOutput(name, NewIOContext(Random()));
                byte[] junk = new byte[i];
                Random().NextBytes(junk);
                o.WriteBytes(junk, junk.Length);
                input.Seek(0);
                o.CopyBytes(input, input.Length());
                o.Dispose();
                IndexInput padded = dir.OpenInput(name, NewIOContext(Random()));
                RandomAccessInput whole = padded.RandomAccessSlice(i, padded.Length() - i);
                AssertEquals(padded.Length() - i, whole.Length());
                for (int j = 0; j < longs.Length; j++)
                {
                    AssertEquals(longs[j], whole.ReadLong(j * 8L));
                }

                padded.Dispose();
            }

            input.Dispose();
        }
    }

    public virtual void TestRandomInt()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testInts")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("ints", NewIOContext(Random()));
            int num = TestUtil.NextInt(Random(), 50, 3000);
            int[] ints = new int[num];
            for (int i = 0; i < ints.Length; i++)
            {
                ints[i] = Random().NextInt();
                output.WriteInt(ints[i]);
            }

            output.Dispose();
            // slice
            IndexInput input = dir.OpenInput("ints", NewIOContext(Random()));
            RandomAccessInput slice = input.RandomAccessSlice(0, input.Length());
            AssertEquals(input.Length(), slice.Length());
            for (int i = 0; i < ints.Length; i++)
            {
                AssertEquals(ints[i], slice.ReadInt(i * 4L));
            }

            // subslices
            for (int i = 1; i < ints.Length; i++)
            {
                long offset = i * 4L;
                RandomAccessInput subslice = input.RandomAccessSlice(offset, input.Length() - offset);
                AssertEquals(input.Length() - offset, subslice.Length());
                for (int j = i; j < ints.Length; j++)
                {
                    AssertEquals(ints[j], subslice.ReadInt((j - i) * 4L));
                }
            }

            // with padding
            for (int i = 0; i < 7; i++)
            {
                string name = "ints-" + i;
                Lucene.Store.IndexOutput o = dir.CreateOutput(name, NewIOContext(Random()));
                byte[] junk = new byte[i];
                Random().NextBytes(junk);
                o.WriteBytes(junk, junk.Length);
                input.Seek(0);
                o.CopyBytes(input, input.Length());
                o.Dispose();
                IndexInput padded = dir.OpenInput(name, NewIOContext(Random()));
                RandomAccessInput whole = padded.RandomAccessSlice(i, padded.Length() - i);
                AssertEquals(padded.Length() - i, whole.Length());
                for (int j = 0; j < ints.Length; j++)
                {
                    AssertEquals(ints[j], whole.ReadInt(j * 4L));
                }

                padded.Dispose();
            }

            input.Dispose();
        }
    }

    public virtual void TestRandomShort()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testShorts")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("shorts", NewIOContext(Random()));
            int num = TestUtil.NextInt(Random(), 50, 3000);
            short[] shorts = new short[num];
            for (int i = 0; i < shorts.Length; i++)
            {
                shorts[i] = (short)(Random().NextInt());
                output.WriteShort(shorts[i]);
            }

            output.Dispose();
            // slice
            IndexInput input = dir.OpenInput("shorts", NewIOContext(Random()));
            RandomAccessInput slice = input.RandomAccessSlice(0, input.Length());
            AssertEquals(input.Length(), slice.Length());
            for (int i = 0; i < shorts.Length; i++)
            {
                AssertEquals(shorts[i], slice.ReadShort(i * 2L));
            }

            // subslices
            for (int i = 1; i < shorts.Length; i++)
            {
                long offset = i * 2L;
                RandomAccessInput subslice = input.RandomAccessSlice(offset, input.Length() - offset);
                AssertEquals(input.Length() - offset, subslice.Length());
                for (int j = i; j < shorts.Length; j++)
                {
                    AssertEquals(shorts[j], subslice.ReadShort((j - i) * 2L));
                }
            }

            // with padding
            for (int i = 0; i < 7; i++)
            {
                string name = "shorts-" + i;
                Lucene.Store.IndexOutput o = dir.CreateOutput(name, NewIOContext(Random()));
                byte[] junk = new byte[i];
                Random().NextBytes(junk);
                o.WriteBytes(junk, junk.Length);
                input.Seek(0);
                o.CopyBytes(input, input.Length());
                o.Dispose();
                IndexInput padded = dir.OpenInput(name, NewIOContext(Random()));
                RandomAccessInput whole = padded.RandomAccessSlice(i, padded.Length() - i);
                AssertEquals(padded.Length() - i, whole.Length());
                for (int j = 0; j < shorts.Length; j++)
                {
                    AssertEquals(shorts[j], whole.ReadShort(j * 2L));
                }

                padded.Dispose();
            }

            input.Dispose();
        }
    }

    public virtual void TestRandomByte()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testBytes")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("bytes", NewIOContext(Random()));
            int num = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 1000, 3000) : TestUtil.NextInt(Random(), 50, 1000);
            byte[] bytes = new byte[num];
            Random().NextBytes(bytes);
            for (int i = 0; i < bytes.Length; i++)
            {
                output.WriteByte(bytes[i]);
            }

            output.Dispose();
            // slice
            IndexInput input = dir.OpenInput("bytes", NewIOContext(Random()));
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
                Lucene.Store.IndexOutput o = dir.CreateOutput(name, NewIOContext(Random()));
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

            input.Dispose();
        }
    }

    protected virtual void AssertBytes(RandomAccessInput slice, byte[] bytes, int bytesOffset)
    {
        int toRead = bytes.Length - bytesOffset;
        for (int i = 0; i < toRead; i++)
        {
            AssertEquals(bytes[bytesOffset + i], slice.ReadByte(i));
            int offset = Random().NextInt(1000);
            byte[] sub1 = new byte[offset + i];
            slice.ReadBytes(0, sub1, offset, i);
            AssertArrayEquals(ArrayUtil.CopyOfSubArray(bytes, bytesOffset, bytesOffset + i), ArrayUtil.CopyOfSubArray(sub1, offset, sub1.Length));
            byte[] sub2 = new byte[offset + toRead - i];
            slice.ReadBytes(i, sub2, offset, toRead - i);
            AssertArrayEquals(ArrayUtil.CopyOfSubArray(bytes, bytesOffset + i, bytes.Length), ArrayUtil.CopyOfSubArray(sub2, offset, sub2.Length));
        }
    }

    /// <summary>
    /// try to stress slices of slices
    /// </summary>
    public virtual void TestSliceOfSlice()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("sliceOfSlice")))
        {
            Lucene.Store.IndexOutput output = dir.CreateOutput("bytes", NewIOContext(Random()));
            int num;
            if (TEST_NIGHTLY)
            {
                num = TestUtil.NextInt(Random(), 250, 2500);
            }
            else
            {
                num = TestUtil.NextInt(Random(), 50, 250);
            }

            byte[] bytes = new byte[num];
            Random().NextBytes(bytes);
            for (int i = 0; i < bytes.Length; i++)
            {
                output.WriteByte(bytes[i]);
            }

            output.Dispose();
            IndexInput input = dir.OpenInput("bytes", NewIOContext(Random()));
            // seek to a random spot should not impact slicing.
            input.Seek(TestUtil.NextLong(Random(), 0, input.Length()));
            for (int i = 0; i < num; i += 16)
            {
                IndexInput slice1 = input.Slice("slice1", i, num - i);
                AssertEquals(0, slice1.GetFilePointer());
                AssertEquals(num - i, slice1.Length());
                // seek to a random spot shouldnt impact slicing.
                slice1.Seek(TestUtil.NextLong(Random(), 0, slice1.Length()));
                for (int j = 0; j < slice1.Length(); j += 16)
                {
                    IndexInput slice2 = slice1.Slice("slice2", j, num - i - j);
                    if (Random().NextBoolean())
                    {
                        // clone shouldn't impact slice data
                        slice2 = slice2.Clone();
                    }

                    AssertEquals(0, slice2.GetFilePointer());
                    AssertEquals(num - i - j, slice2.Length());
                    byte[] data = new byte[num];
                    Array.Copy(bytes, 0, data, 0, i + j);
                    if (Random().NextBoolean())
                    {
                        // read the bytes for this slice-of-slice
                        slice2.ReadBytes(data, i + j, num - i - j);
                    }
                    else
                    {
                        // seek to a random spot in between, read some, seek back and read the rest
                        long seek = TestUtil.NextLong(Random(), 0, slice2.Length());
                        slice2.Seek(seek);
                        slice2.ReadBytes(data, (int)((i + j + seek)), (int)((num - i - j - seek)));
                        slice2.Seek(0);
                        slice2.ReadBytes(data, i + j, (int)(seek));
                    }

                    AssertArrayEquals(bytes, data);
                }
            }

            input.Dispose();
        }
    }

    /// <summary>
    /// This test that writes larger than the size of the buffer output will correctly increment the
    /// file pointer.
    /// </summary>
    public virtual void TestLargeWrites()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("largeWrites")))
        {
            Lucene.Store.IndexOutput os = dir.CreateOutput("testBufferStart.txt", NewIOContext(Random()));
            byte[] largeBuf = new byte[2048];
            Random().NextBytes(largeBuf);
            long currentPos = os.GetFilePointer();
            os.WriteBytes(largeBuf, largeBuf.Length);
            try
            {
                AssertEquals(currentPos + largeBuf.Length, os.GetFilePointer());
            }
            finally
            {
                os.Dispose();
            }
        }
    }

    // LUCENE-6084
    public virtual void TestIndexOutputToString()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            Lucene.Store.IndexOutput @out = dir.CreateOutput("camelCase.txt", NewIOContext(Random()));
            AssertThat(@out.ToString(), ContainsString("camelCase.txt"));
            @out.Dispose();
        }
    }

    public virtual void TestDoubleCloseOutput()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            Lucene.Store.IndexOutput @out = dir.CreateOutput("foobar", NewIOContext(Random()));
            @out.WriteString("testing");
            @out.Dispose();
            // close again
            @out.Dispose();
        }
    }

    public virtual void TestDoubleCloseInput()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            Lucene.Store.IndexOutput @out = dir.CreateOutput("foobar", NewIOContext(Random()));
            @out.WriteString("testing");
            @out.Dispose();
            IndexInput @in = dir.OpenInput("foobar", NewIOContext(Random()));
            AssertEquals("testing", @in.ReadString());
            @in.Dispose();
            // close again
            @in.Dispose();
        }
    }

    public virtual void TestCreateTempOutput()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            IList<string> names = new List<string>();
            int iters = AtLeast(50);
            for (int iter = 0; iter < iters; iter++)
            {
                Lucene.Store.IndexOutput @out = dir.CreateTempOutput("foo", "bar", NewIOContext(Random()));
                names.Add(@out.GetName());
                @out.WriteVInt(iter);
                @out.Dispose();
            }

            for (int iter = 0; iter < iters; iter++)
            {
                IndexInput @in = dir.OpenInput(names[iter], NewIOContext(Random()));
                AssertEquals(iter, @in.ReadVInt());
                @in.Dispose();
            }

            HashSet<string> files = DummyArrays.Stream(dir.ListAll()).Filter(((file) => !ExtrasFS.IsExtra(file))).Collect(Collectors.ToSet<string>());
            AssertThat(files.ToList(), ContainsInAnyOrder(names.ToArray()));
        }
    }

    public virtual void TestCreateOutputForExistingFile()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            string name = "file";
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
            {
                if (!(@out != null))
                    throw new InvalidOperationException("@out!=null");
            }

            // Try to create an existing file should fail.
            ExpectThrows<FileAlreadyExistsException>(typeof(FileAlreadyExistsException), (() =>
            {
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
                {
                    if (!(@out != null))
                        throw new InvalidOperationException("@out!=null");
                }
            }));
            // Delete file and try to recreate it.
            dir.DeleteFile(name);
            dir.CreateOutput(name, IOContext.DEFAULT).Dispose();
        }
    }

    public virtual void TestSeekToEndOfFile()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("a", IOContext.DEFAULT))
            {
                for (int i = 0; i < 1024; ++i)
                {
                    @out.WriteByte((byte)(0));
                }
            }

            using (IndexInput @in = dir.OpenInput("a", IOContext.DEFAULT))
            {
                @in.Seek(100);
                AssertEquals(100, @in.GetFilePointer());
                @in.Seek(1024);
                AssertEquals(1024, @in.GetFilePointer());
            }
        }
    }

    public virtual void TestSeekBeyondEndOfFile()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("a", IOContext.DEFAULT))
            {
                for (int i = 0; i < 1024; ++i)
                {
                    @out.WriteByte((byte)(0));
                }
            }

            using (IndexInput @in = dir.OpenInput("a", IOContext.DEFAULT))
            {
                @in.Seek(100);
                AssertEquals(100, @in.GetFilePointer());
                ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
                {
                    @in.Seek(1025);
                }));
            }
        }
    }

    // Make sure the FSDirectory impl properly "emulates" deletions on filesystems (Windows) with
    // buggy deleteFile:
    public virtual void TestPendingDeletions()
    {
        using (Lucene.Store.Directory dir = GetDirectory(AddVirusChecker(CreateTempDir())))
        {
            AssumeTrue("we can only install VirusCheckingFS on an FSDirectory", dir is FSDirectory);
            FSDirectory fsDir = (FSDirectory)(dir);
            // Keep trying until virus checker refuses to delete:
            string fileName;
            while (true)
            {
                // create a random filename (segment file name style), so it cannot hit windows problem with
                // special filenames ("con", "com1",...):
                string candidate = IndexFileNames.SegmentFileName(TestUtil.RandomSimpleString(Random(), 1, 6), TestUtil.RandomSimpleString(Random()), "test");
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput(candidate, IOContext.DEFAULT))
                {
                    // just fake access to prevent compiler warning
                    @out.GetFilePointer();
                }

                fsDir.DeleteFile(candidate);
                if (fsDir.GetPendingDeletions().Count > 0)
                {
                    // good: virus checker struck and prevented deletion of fileName
                    fileName = candidate;
                    break;
                }
            }

            // Make sure listAll does NOT include the file:
            AssertThat(fsDir.ListAll(), Not(HasItemInArray(fileName)));
            // Make sure fileLength claims it's deleted:
            ExpectThrows<System.IO.FileNotFoundException>(typeof(System.IO.FileNotFoundException), (() =>
            {
                fsDir.FileLength(fileName);
            }));
            // Make sure rename fails:
            ExpectThrows<System.IO.FileNotFoundException>(typeof(System.IO.FileNotFoundException), (() =>
            {
                fsDir.Rename(fileName, "file2");
            }));
            // Make sure delete fails:
            ExpectThrows<System.IO.FileNotFoundException>(typeof(System.IO.FileNotFoundException), (() =>
            {
                fsDir.DeleteFile(fileName);
            }));
            // Make sure we cannot open it for reading:
            ExpectThrowsAnyOf<FileNotFoundException>(DummyArrays.AsList(typeof(System.IO.FileNotFoundException), typeof(FileNotFoundException)), (() =>
            {
                fsDir.OpenInput(fileName, IOContext.DEFAULT);
            }));
        }
    }

    public virtual void TestListAllIsSorted()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            int count = AtLeast(20);
            HashSet<string> names = new HashSet<string>();
            while (names.Count < count)
            {
                // create a random filename (segment file name style), so it cannot hit windows problem with
                // special filenames ("con", "com1",...):
                string name = IndexFileNames.SegmentFileName(TestUtil.RandomSimpleString(Random(), 1, 6), TestUtil.RandomSimpleString(Random()), "test");
                if (Random().NextInt(5) == 1)
                {
                    Lucene.Store.IndexOutput @out = dir.CreateTempOutput(name, "foo", IOContext.DEFAULT);
                    names.Add(@out.GetName());
                    @out.Dispose();
                }
                else if (names.Contains(name) == false)
                {
                    Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT);
                    names.Add(@out.GetName());
                    @out.Dispose();
                }
            }

            string[] actual = dir.ListAll();
            string[] expected = (string[])actual.Clone();
            DummyArrays.Sort(expected);
            AssertArrayEquals(expected, actual);
        }
    }

    public virtual void TestDataTypes()
    {
        int[] values = new int[]
        {
            43,
            12345,
            123456,
            1234567890
        };
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testDataTypes")))
        {
            Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT);
            @out.WriteByte((byte)(43));
            @out.WriteShort((short)(12345));
            @out.WriteInt(1234567890);
            @out.WriteGroupVInts(values, 4);
            @out.WriteLong(1234567890123456789L);
            @out.Dispose();
            int[] restored = new int[4];
            IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT);
            AssertEquals(43, @in.ReadByte());
            AssertEquals(12345, @in.ReadShort());
            AssertEquals(1234567890, @in.ReadInt());
            GroupVIntUtil.ReadGroupVInts(@in, restored, 4);
            AssertArrayEquals(values, restored);
            AssertEquals(1234567890123456789L, @in.ReadLong());
            @in.Dispose();
        }
    }

    [Obsolete("Obsolete")]
    public virtual void TestGroupVIntOverflow()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testGroupVIntOverflow")))
        {
            int size = 32;
            long[] values = new long[size];
            long[] restore = new long[size];
            // values[0] = 2147483648 as long, but as int it is -2147483648
            values[0] = 1L << 31;
            for (int i = 0; i < size; i++)
            {
                if (Random().NextBoolean())
                {
                    values[i] = values[0];
                }
            }

            // a smaller limit value cover default implementation of readGroupVInts
            // and a bigger limit value cover the faster implementation.
            int limit = Random().NextInt(1, size);
            Lucene.Store.IndexOutput @out = dir.CreateOutput("test", IOContext.DEFAULT);
            @out.WriteGroupVInts(values, limit);
            @out.Dispose();
            using (IndexInput @in = dir.OpenInput("test", IOContext.DEFAULT))
            {
                GroupVIntUtil.ReadGroupVInts(@in, restore, limit);
                for (int i = 0; i < limit; i++)
                {
                    AssertEquals(values[i], restore[i]);
                }
            }

            values[0] = 0xFFFFFFFFL + 1;
            AssertThrows(typeof(OverflowException), (() => @out.WriteGroupVInts(values, 4)));
        }
    }

    public virtual void TestGroupVInt()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testGroupVInt")))
        {
            // test fallback to default implementation of readGroupVInt
            DoTestGroupVInt(dir, 5, 1, 6, 8);
            // use more iterations to covers all bpv
            DoTestGroupVInt(dir, AtLeast(100), 1, 31, 128); // we use BaseChunkedDirectoryTestCase#testGroupVIntMultiBlocks cover multiple blocks for
        // ByteBuffersDataInput and MMapDirectory
        }
    }

    protected virtual void DoTestGroupVInt(Lucene.Store.Directory dir, int iterations, int minBpv, int maxBpv, int maxNumValues)
    {
        int[] values = new int[maxNumValues];
        int[] numValuesArray = new int[iterations];
        Lucene.Store.IndexOutput groupVIntOut = dir.CreateOutput("group-varint", IOContext.DEFAULT);
        Lucene.Store.IndexOutput vIntOut = dir.CreateOutput("vint", IOContext.DEFAULT);
        // encode
        for (int iter = 0; iter < iterations; iter++)
        {
            int bpv = TestUtil.NextInt(Random(), minBpv, maxBpv);
            numValuesArray[iter] = TestUtil.NextInt(Random(), 1, maxNumValues);
            for (int j = 0; j < numValuesArray[iter]; j++)
            {
                values[j] = RandomNumbers.RandomIntBetween(Random(), 0, (int)(PackedInts.MaxValue(bpv)));
                vIntOut.WriteVInt(values[j]);
            }

            groupVIntOut.WriteGroupVInts(values, numValuesArray[iter]);
        }

        groupVIntOut.Dispose();
        vIntOut.Dispose();
        // decode
        IndexInput groupVIntIn = dir.OpenInput("group-varint", IOContext.DEFAULT);
        IndexInput vIntIn = dir.OpenInput("vint", IOContext.DEFAULT);
        for (int iter = 0; iter < iterations; iter++)
        {
            GroupVIntUtil.ReadGroupVInts(groupVIntIn, values, numValuesArray[iter]);
            for (int j = 0; j < numValuesArray[iter]; j++)
            {
                AssertEquals(vIntIn.ReadVInt(), values[j]);
            }
        }

        groupVIntIn.Dispose();
        vIntIn.Dispose();
        dir.DeleteFile("group-varint");
        dir.DeleteFile("vint");
    }

    public virtual void TestPrefetch()
    {
        DoTestPrefetch(0);
    }

    public virtual void TestPrefetchOnSlice()
    {
        DoTestPrefetch(TestUtil.NextInt(Random(), 1, 1024));
    }

    private void DoTestPrefetch(int startOffset)
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            int totalLength = startOffset + TestUtil.NextInt(Random(), 16384, 65536);
            byte[] arr = new byte[totalLength];
            Random().NextBytes(arr);
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("temp.bin", IOContext.DEFAULT))
            {
                @out.WriteBytes(arr, arr.Length);
            }

            byte[] temp = new byte[2048];
            using (IndexInput orig = dir.OpenInput("temp.bin", IOContext.DEFAULT))
            {
                IndexInput @in;
                if (startOffset == 0)
                {
                    @in = orig.Clone();
                }
                else
                {
                    @in = orig.Slice("slice", startOffset, totalLength - startOffset);
                }

                for (int i = 0; i < 10000; ++i)
                {
                    int offset = TestUtil.NextInt(Random(), 0, (int)(@in.Length()) - 1);
                    if (Random().NextBoolean())
                    {
                        long prefetchLength = TestUtil.NextLong(Random(), 1, @in.Length() - offset);
                        @in.Prefetch(offset, prefetchLength);
                    }

                    @in.Seek(offset);
                    AssertEquals(offset, @in.GetFilePointer());
                    switch (Random().NextInt(100))
                    {
                        case 0:
                            AssertEquals(arr[startOffset + offset], @in.ReadByte());
                            break;
                        case 1:
                            if (@in.Length() - offset >= sizeof(long) )
                            {
                                AssertEquals((long)(BitUtil.VH_LE_LONG.Get(arr, startOffset + offset)), @in.ReadLong());
                            }

                            break;
                        default:
                            int readLength = TestUtil.NextInt(Random(), 1, (int)(Math.Min(temp.Length, @in.Length() - offset)));
                            @in.ReadBytes(temp, 0, readLength);
                            AssertArrayEquals(ArrayUtil.CopyOfSubArray(arr, startOffset + offset, startOffset + offset + readLength), ArrayUtil.CopyOfSubArray(temp, 0, readLength));
                            break;
                    }
                }
            }
        }
    }

    public virtual void TestIsLoaded()
    {
        TestIsLoaded(0);
    }

    public virtual void TestIsLoadedOnSlice()
    {
        TestIsLoaded(TestUtil.NextInt(Random(), 1, 1024));
    }

    private void TestIsLoaded(int startOffset)
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            Lucene.Store.Directory inner = FilterDirectory.Unwrap(dir);
            if (inner is FileSwitchDirectory fsd)
            {
                // We check the secondary directory based on the assumption that the file in this test will
                // always route there.
                inner = FilterDirectory.Unwrap(fsd.GetSecondaryDir());
            }

            MMapDirectory mMapDir = inner is MMapDirectory mmap ? mmap : null;
            if (mMapDir != null)
            {
                mMapDir.SetPreload(MMapDirectory.ALL_FILES);
            }

            int totalLength = startOffset + TestUtil.NextInt(Random(), 16384, 65536);
            byte[] arr = new byte[totalLength];
            Random().NextBytes(arr);
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("temp.bin", IOContext.DEFAULT))
            {
                @out.WriteBytes(arr, arr.Length);
            }

            using (IndexInput orig = dir.OpenInput("temp.bin", IOContext.DEFAULT))
            {
                IndexInput @in;
                if (startOffset == 0)
                {
                    @in = orig.Clone();
                }
                else
                {
                    @in = orig.Slice("slice", startOffset, totalLength - startOffset);
                }

                var loaded = @in.IsLoaded();
                if (Constants.WINDOWS)
                {
                }
                else if (mMapDir != null)
                {
                    var wrappers = WrapperClasses(dir);
                    // NRTCachingDirectory may return index inputs from cache and this
                    // depends on segment size.
                    if (wrappers.Stream().AnyMatch(w => typeof(NRTCachingDirectory).IsAssignableFrom(w)))
                    {
                    }
                    else if (wrappers.Stream().AnyMatch(((clz) => clz.GetName().Contains("DirectIO"))))
                    {
                    }
                    else
                    {
                        AssertTrue(loaded.IsPresent());
                        AssertTrue(loaded.Get());
                    }
                }
            }
        }
    }

    private HashSet<Type> WrapperClasses(Lucene.Store.Directory dir)
    {
        LinkedHashSet<Type> wrappers = new LinkedHashSet<Type>();
        while (dir is FilterDirectory fd)
        {
            wrappers.Add(fd.GetType());
            dir = fd.GetDelegate();
        }

        return wrappers;
    }
}