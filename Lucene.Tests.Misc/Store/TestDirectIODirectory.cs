using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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

public class TestDirectIODirectory : BaseDirectoryTestCase
{
    [BeforeClass]
    public static void CheckSupported()
    {
        AssumeTrue("This test required a JDK version that has support for ExtendedOpenOption.DIRECT", DirectIODirectory.ExtendedOpenOption_DIRECT != null);
        // jdk supports it, let's check that the filesystem does too
        System.IO.DirectoryInfo path = CreateTempDir("directIOProbe");
        try
        {
            using (Lucene.Store.Directory dir = Open(path))
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("out", IOContext.DEFAULT))
            {
                @out.WriteString("test");
            }
        }
        catch (System.IO.IOException e)
        {
            AssumeNoException("test requires filesystem that supports Direct IO", e);
        }
    }

    private static DirectIODirectory Open(System.IO.DirectoryInfo path)
    {
        return new AnonymousDirectIODirectory(FSDirectory.Open(path));
    }

    private sealed class AnonymousDirectIODirectory : DirectIODirectory
    {
        protected override bool UseDirectIO(string name, Lucene.Store.IOContext context, OptionalLong fileLength)
        {
            return true;
        }
    }

    protected override DirectIODirectory GetDirectory(System.IO.DirectoryInfo path)
    {
        return Open(path);
    }

    public virtual void TestIndexWriteRead()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testDirectIODirectory")))
        {
            using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                Lucene.Document.Field field = NewField("field", "foo bar", TextField.TYPE_STORED);
                doc.Add(field);
                iw.AddDocument(doc);
                iw.Commit();
            }

            using (IndexReader ir = DirectoryReader.Open(dir))
            {
                IndexSearcher s = NewSearcher(ir);
                AssertEquals(1, s.Count(new PhraseQuery("field", "foo", "bar")));
            }
        }
    }

    public virtual void TestIllegalEOFWithFileSizeMultipleOfBlockSize()
    {
        System.IO.DirectoryInfo path = CreateTempDir("testIllegalEOF");
        int fileSize = Math.ToIntExact(Files.GetFileStore(path).GetBlockSize()) * 2;
        using (Lucene.Store.Directory dir = GetDirectory(path))
        {
            Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random()));
            byte[] b = new byte[fileSize];
            o.WriteBytes(b, 0, fileSize);
            o.Dispose();
            IndexInput i = dir.OpenInput("out", NewIOContext(Random()));
            i.Seek(fileSize);
            // Seeking past EOF should always throw EOFException
            ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.Seek(fileSize + RandomizedTest.RandomIntBetween(1, 2048))));
            // Reading immediately after seeking past EOF should throw EOFException
            ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadByte()));
            i.Dispose();
        }
    }

    public virtual void TestReadPastEOFShouldThrowEOFExceptionWithEmptyFile()
    {
        // fileSize needs to be 0 to test this condition. Do not randomize.
        int fileSize = 0;
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testReadPastEOF")))
        {
            using (Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random())))
            {
                o.WriteBytes(new byte[fileSize], 0, fileSize);
            }

            using (IndexInput i = dir.OpenInput("out", NewIOContext(Random())))
            {
                i.Seek(fileSize);
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadByte()));
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadBytes(new byte[1], 0, 1)));
            }

            using (IndexInput i = dir.OpenInput("out", NewIOContext(Random())))
            {
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.Seek(fileSize + RandomizedTest.RandomIntBetween(1, 2048))));
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadByte()));
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadBytes(new byte[1], 0, 1)));
            }

            using (IndexInput i = dir.OpenInput("out", NewIOContext(Random())))
            {
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadByte()));
            }

            using (IndexInput i = dir.OpenInput("out", NewIOContext(Random())))
            {
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadBytes(new byte[1], 0, 1)));
            }
        }
    }

    public virtual void TestSeekPastEOFAndRead()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir("testSeekPastEOF")))
        {
            int len = Random().NextInt(2048);
            using (Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random())))
            {
                byte[] b = new byte[len];
                o.WriteBytes(b, 0, len);
            }

            using (IndexInput i = dir.OpenInput("out", NewIOContext(Random())))
            {
                // Seeking past EOF should always throw EOFException
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.Seek(len + RandomizedTest.RandomIntBetween(1, 2048))));
                // Reading immediately after seeking past EOF should throw EOFException
                ExpectThrows(typeof(System.IO.EndOfStreamException), (() => i.ReadByte()));
            }
        }
    }

    public virtual void TestUseDirectIODefaults()
    {
        System.IO.DirectoryInfo path = CreateTempDir("testUseDirectIODefaults");
        using (DirectIODirectory dir = new DirectIODirectory(FSDirectory.Open(path)))
        {
            long largeSize = DirectIODirectory.DEFAULT_MIN_BYTES_DIRECT + Random().NextInt(10000);
            long smallSize = Random().NextInt(Math.ToIntExact(DirectIODirectory.DEFAULT_MIN_BYTES_DIRECT));
            int numDocs = Random().NextInt(1000);
            AssertFalse(dir.UseDirectIO("dummy", IOContext.DEFAULT, OptionalLong.Empty()));
            AssertTrue(dir.UseDirectIO("dummy", IOContext.Merge(new MergeInfo(numDocs, largeSize, true, -1)), OptionalLong.Empty()));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Merge(new MergeInfo(numDocs, smallSize, true, -1)), OptionalLong.Empty()));
            AssertTrue(dir.UseDirectIO("dummy", IOContext.Merge(new MergeInfo(numDocs, largeSize, true, -1)), OptionalLong.Of(largeSize)));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Merge(new MergeInfo(numDocs, smallSize, true, -1)), OptionalLong.Of(smallSize)));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Merge(new MergeInfo(numDocs, smallSize, true, -1)), OptionalLong.Of(largeSize)));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Merge(new MergeInfo(numDocs, largeSize, true, -1)), OptionalLong.Of(smallSize)));

            // a merge that does not say how large it is leaves the decision to the file length
            AssertTrue(dir.UseDirectIO("dummy", IOContext.Merge(), OptionalLong.Of(largeSize)));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Merge(), OptionalLong.Of(smallSize)));

            AssertFalse(dir.UseDirectIO("dummy", IOContext.Flush(new FlushInfo(numDocs, largeSize)), OptionalLong.Empty()));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Flush(new FlushInfo(numDocs, smallSize)), OptionalLong.Empty()));
            AssertFalse(dir.UseDirectIO("dummy", IOContext.Flush(new FlushInfo(numDocs, largeSize)), OptionalLong.Of(largeSize)));
        }
    }

    // Ping-pong seeks should be really fast, since the position should be within buffer.
    // The test should complete within sub-second times, not minutes.
    public virtual void TestSeekSmall()
    {
        System.IO.DirectoryInfo tmpDir = CreateTempDir("testSeekSmall");
        using (Lucene.Store.Directory dir = GetDirectory(tmpDir))
        {
            int len = AtLeast(100);
            using (Lucene.Store.IndexOutput o = dir.CreateOutput("out", NewIOContext(Random())))
            {
                byte[] b = new byte[len];
                for (int i = 0; i < len; i++)
                {
                    b[i] = (byte)(i);
                }

                o.WriteBytes(b, 0, len);
            }

            using (IndexInput @in = dir.OpenInput("out", NewIOContext(Random())))
            {
                for (int i = 0; i < 100000; i++)
                {
                    @in.Seek(2);
                    AssertEquals(2, @in.ReadByte());
                    @in.Seek(1);
                    AssertEquals(1, @in.ReadByte());
                    @in.Seek(0);
                    AssertEquals(0, @in.ReadByte());
                }
            }
        }
    }
}
