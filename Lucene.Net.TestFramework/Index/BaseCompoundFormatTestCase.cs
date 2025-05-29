using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseCompoundFormatTestCase : BaseIndexFileFormatTestCase
{
    // test that empty CFS is empty
    public virtual void TestEmpty()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.EmptySet());
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        AssertEquals(0, cfs.ListAll().Length);
        cfs.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// This test creates compound file based on a single file. Files of different sizes are tested: 0,
    /// 1, 10, 100 bytes.
    /// </summary>
    public virtual void TestSingleFile()
    {
        int[] data = new int[]
        {
            0,
            1,
            10,
            100
        };
        for (int i = 0; i < data.Length; i++)
        {
            string testfile = "_" + i + ".test";
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_" + i);
            CreateSequenceFile(dir, testfile, (byte)(0), data[i], si.GetId(), "suffix");
            si.SetFiles(Collections.Singleton(testfile));
            si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
            Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
            IndexInput expected = dir.OpenInput(testfile, NewIOContext(Random()));
            IndexInput actual = cfs.OpenInput(testfile, NewIOContext(Random()));
            AssertSameStreams(testfile, expected, actual);
            AssertSameSeekBehavior(testfile, expected, actual);
            expected.Dispose();
            actual.Dispose();
            cfs.Dispose();
            dir.Dispose();
        }
    }

    /// <summary>
    /// This test creates compound file based on two files.
    /// </summary>
    public virtual void TestTwoFiles()
    {
        string[] files = new[]
        {
            "_123.d1",
            "_123.d2"
        };
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        CreateSequenceFile(dir, files[0], (byte)(0), 15, si.GetId(), "suffix");
        CreateSequenceFile(dir, files[1], (byte)(0), 114, si.GetId(), "suffix");
        si.SetFiles(Arrays.AsList(files));
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        foreach (string file in files)
        {
            IndexInput expected = dir.OpenInput(file, NewIOContext(Random()));
            IndexInput actual = cfs.OpenInput(file, NewIOContext(Random()));
            AssertSameStreams(file, expected, actual);
            AssertSameSeekBehavior(file, expected, actual);
            expected.Dispose();
            actual.Dispose();
        }

        cfs.Dispose();
        dir.Dispose();
    }

    // test that a second call to close() behaves according to Closeable
    public virtual void TestDoubleClose()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, IOContext.DEFAULT))
        {
            CodecUtil.WriteIndexHeader(@out, "Foo", 0, si.GetId(), "suffix");
            @out.WriteInt(3);
            CodecUtil.WriteFooter(@out);
        }

        si.SetFiles(Collections.Singleton(testfile));
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        AssertEquals(1, cfs.ListAll().Length);
        cfs.Dispose();
        // second close should not throw exception
        cfs.Dispose();
        dir.Dispose();
    }

    // LUCENE-5724: things like NRTCachingDir rely upon IOContext being properly passed down
    public virtual void TestPassIOContext()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.IOContext myContext = IOContext.DEFAULT;
        Org.Apache.Lucene.Store.Directory dir = new AnonymousFilterDirectory(NewDirectory(), myContext);
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, myContext))
        {
            CodecUtil.WriteIndexHeader(@out, "Foo", 0, si.GetId(), "suffix");
            @out.WriteInt(3);
            CodecUtil.WriteFooter(@out);
        }

        si.SetFiles(Collections.Singleton(testfile));
        si.GetCodec().CompoundFormat().Write(dir, si, myContext);
        dir.Dispose();
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            AssertSame(myContext, context);
            return base.CreateOutput(name, context);
        }

        private readonly Org.Apache.Lucene.Store.Directory @in;
        private readonly Org.Apache.Lucene.Store.IOContext myContext;
        public AnonymousFilterDirectory(Org.Apache.Lucene.Store.Directory @in, Org.Apache.Lucene.Store.IOContext myContext) : base(@in)
        {
            this.myContext = myContext;
        }
    }

    // LUCENE-5724: actually test we play nice with NRTCachingDir and massive file
    public virtual void TestLargeCFS()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.IOContext context = new Org.Apache.Lucene.Store.IOContext(new FlushInfo(0, 512 * 1024 * 1024));
        Org.Apache.Lucene.Store.Directory dir = new NRTCachingDirectory(NewFSDirectory(CreateTempDir()), 2.0, 25.0);
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, context))
        {
            CodecUtil.WriteIndexHeader(@out, "Foo", 0, si.GetId(), "suffix");
            byte[] bytes = new byte[512];
            for (int i = 0; i < 1024 * 1024; i++)
            {
                @out.WriteBytes(bytes, 0, bytes.Length);
            }

            CodecUtil.WriteFooter(@out);
        }

        si.SetFiles(Collections.Singleton(testfile));
        si.GetCodec().CompoundFormat().Write(dir, si, context);
        dir.Dispose();
    }

    // Just tests that we can open all files returned by listAll
    public virtual void TestListAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // riw should sometimes create docvalues fields, etc
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // these fields should sometimes get term vectors, etc
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        Org.Apache.Lucene.Document.Field bodyField = NewTextField("body", "", Field.Store.NO);
        doc.Add(idField);
        doc.Add(bodyField);
        for (int i = 0; i < 100; i++)
        {
            idField.SetStringValue(Convert.ToString(i));
            bodyField.SetStringValue(TestUtil.RandomUnicodeString(Random()));
            riw.AddDocument(doc);
            if (Random().NextInt(7) == 0)
            {
                riw.Commit();
            }
        }

        riw.Dispose();
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
        foreach (SegmentCommitInfo si in infos)
        {
            if (si.info.GetUseCompoundFile())
            {
                using (Org.Apache.Lucene.Store.Directory cfsDir = si.info.GetCodec().CompoundFormat().GetCompoundReader(dir, si.info, NewIOContext(Random())))
                {
                    foreach (string cfsFile in cfsDir.ListAll())
                    {
                        using (IndexInput cfsIn = cfsDir.OpenInput(cfsFile, IOContext.DEFAULT))
                        {
                            if (!(cfsIn != null))
                                Debug.Fail("cfsIn!=null");
                        }
                    }
                }
            }
        }

        dir.Dispose();
    }

    // test that cfs reader is read-only
    public virtual void TestCreateOutputDisabled()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.EmptyList());
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            cfs.CreateOutput("bogus", IOContext.DEFAULT);
        }));
        cfs.Dispose();
        dir.Dispose();
    }

    // test that cfs reader is read-only
    public virtual void TestDeleteFileDisabled()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, IOContext.DEFAULT);
        @out.WriteInt(3);
        @out.Dispose();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.EmptyList());
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            cfs.DeleteFile(testfile);
        }));
        cfs.Dispose();
        dir.Dispose();
    }

    // test that cfs reader is read-only
    public virtual void TestRenameFileDisabled()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, IOContext.DEFAULT);
        @out.WriteInt(3);
        @out.Dispose();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.EmptyList());
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            cfs.Rename(testfile, "bogus");
        }));
        cfs.Dispose();
        dir.Dispose();
    }

    // test that cfs reader is read-only
    public virtual void TestSyncDisabled()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, IOContext.DEFAULT);
        @out.WriteInt(3);
        @out.Dispose();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.EmptyList());
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            cfs.Sync(Collections.Singleton(testfile));
        }));
        cfs.Dispose();
        dir.Dispose();
    }

    // test that cfs reader is read-only
    public virtual void TestMakeLockDisabled()
    {
        string testfile = "_123.test";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(testfile, IOContext.DEFAULT);
        @out.WriteInt(3);
        @out.Dispose();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.EmptyList());
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            cfs.ObtainLock("foobar");
        }));
        cfs.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// This test creates a compound file based on a large number of files of various length. The file
    /// content is generated randomly. The sizes range from 0 to 1Mb. Some of the sizes are selected to
    /// test the buffering logic in the file reading code. For this the chunk variable is set to the
    /// length of the buffer used internally by the compound file logic.
    /// </summary>
    public virtual void TestRandomFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // Setup the test segment
        string segment = "_123";
        // internal buffer size used by the stream
        int chunk = 1024;
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        byte[] segId = si.GetId();
        CreateRandomFile(dir, segment + ".zero", 0, segId);
        CreateRandomFile(dir, segment + ".one", 1, segId);
        CreateRandomFile(dir, segment + ".ten", 10, segId);
        CreateRandomFile(dir, segment + ".hundred", 100, segId);
        CreateRandomFile(dir, segment + ".big1", chunk, segId);
        CreateRandomFile(dir, segment + ".big2", chunk - 1, segId);
        CreateRandomFile(dir, segment + ".big3", chunk + 1, segId);
        CreateRandomFile(dir, segment + ".big4", 3 * chunk, segId);
        CreateRandomFile(dir, segment + ".big5", 3 * chunk - 1, segId);
        CreateRandomFile(dir, segment + ".big6", 3 * chunk + 1, segId);
        CreateRandomFile(dir, segment + ".big7", 1000 * chunk, segId);
        IList<string> files = new List();
        foreach (string file in dir.ListAll())
        {
            if (file.StartsWith(segment))
            {
                files.Add(file);
            }
        }

        si.SetFiles(files);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        foreach (string file in files)
        {
            IndexInput check = dir.OpenInput(file, NewIOContext(Random()));
            IndexInput test = cfs.OpenInput(file, NewIOContext(Random()));
            AssertSameStreams(file, check, test);
            AssertSameSeekBehavior(file, check, test);
            test.Dispose();
            check.Dispose();
        }

        cfs.Dispose();
        dir.Dispose();
    }

    // Make sure we don't somehow use more than 1 descriptor
    // when reading a CFS with many subs:
    public virtual void TestManySubFiles()
    {
        MockDirectoryWrapper dir = NewMockFSDirectory(CreateTempDir("CFSManySubFiles"));
        int FILE_COUNT = AtLeast(500);
        IList<string> files = new List();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        for (int fileIdx = 0; fileIdx < FILE_COUNT; fileIdx++)
        {
            string file = "_123." + fileIdx;
            files.Add(file);
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(file, NewIOContext(Random())))
            {
                CodecUtil.WriteIndexHeader(@out, "Foo", 0, si.GetId(), "suffix");
                @out.WriteByte((byte)(fileIdx));
                CodecUtil.WriteFooter(@out);
            }
        }

        AssertEquals(0, dir.GetFileHandleCount());
        si.SetFiles(files);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        IndexInput[] ins = new IndexInput[FILE_COUNT];
        for (int fileIdx = 0; fileIdx < FILE_COUNT; fileIdx++)
        {
            ins[fileIdx] = cfs.OpenInput("_123." + fileIdx, NewIOContext(Random()));
            CodecUtil.CheckIndexHeader(ins[fileIdx], "Foo", 0, 0, si.GetId(), "suffix");
        }

        AssertEquals(1, dir.GetFileHandleCount());
        for (int fileIdx = 0; fileIdx < FILE_COUNT; fileIdx++)
        {
            AssertEquals((byte)(fileIdx), ins[fileIdx].ReadByte());
        }

        AssertEquals(1, dir.GetFileHandleCount());
        for (int fileIdx = 0; fileIdx < FILE_COUNT; fileIdx++)
        {
            ins[fileIdx].Dispose();
        }

        cfs.Dispose();
        dir.Dispose();
    }

    public virtual void TestClonedStreamsClosing()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.Directory cr = CreateLargeCFS(dir);
        // basic clone
        IndexInput expected = dir.OpenInput("_123.f11", NewIOContext(Random()));
        IndexInput one = cr.OpenInput("_123.f11", NewIOContext(Random()));
        IndexInput two = one.Clone();
        AssertSameStreams("basic clone one", expected, one);
        expected.Seek(0);
        AssertSameStreams("basic clone two", expected, two);
        // Now close the compound reader
        cr.Dispose();
        expected.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// This test opens two files from a compound stream and verifies that their file positions are
    /// independent of each other.
    /// </summary>
    public virtual void TestRandomAccess()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.Directory cr = CreateLargeCFS(dir);
        // Open two files
        IndexInput e1 = dir.OpenInput("_123.f11", NewIOContext(Random()));
        IndexInput e2 = dir.OpenInput("_123.f3", NewIOContext(Random()));
        IndexInput a1 = cr.OpenInput("_123.f11", NewIOContext(Random()));
        IndexInput a2 = dir.OpenInput("_123.f3", NewIOContext(Random()));
        // Seek the first pair
        e1.Seek(100);
        a1.Seek(100);
        AssertEquals(100, e1.GetFilePointer());
        AssertEquals(100, a1.GetFilePointer());
        byte be1 = e1.ReadByte();
        byte ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        // Now seek the second pair
        e2.Seek(1027);
        a2.Seek(1027);
        AssertEquals(1027, e2.GetFilePointer());
        AssertEquals(1027, a2.GetFilePointer());
        byte be2 = e2.ReadByte();
        byte ba2 = a2.ReadByte();
        AssertEquals(be2, ba2);
        // Now make sure the first one didn't move
        AssertEquals(101, e1.GetFilePointer());
        AssertEquals(101, a1.GetFilePointer());
        be1 = e1.ReadByte();
        ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        // Now more the first one again, past the buffer length
        e1.Seek(1910);
        a1.Seek(1910);
        AssertEquals(1910, e1.GetFilePointer());
        AssertEquals(1910, a1.GetFilePointer());
        be1 = e1.ReadByte();
        ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        // Now make sure the second set didn't move
        AssertEquals(1028, e2.GetFilePointer());
        AssertEquals(1028, a2.GetFilePointer());
        be2 = e2.ReadByte();
        ba2 = a2.ReadByte();
        AssertEquals(be2, ba2);
        // Move the second set back, again cross the buffer size
        e2.Seek(17);
        a2.Seek(17);
        AssertEquals(17, e2.GetFilePointer());
        AssertEquals(17, a2.GetFilePointer());
        be2 = e2.ReadByte();
        ba2 = a2.ReadByte();
        AssertEquals(be2, ba2);
        // Finally, make sure the first set didn't move
        // Now make sure the first one didn't move
        AssertEquals(1911, e1.GetFilePointer());
        AssertEquals(1911, a1.GetFilePointer());
        be1 = e1.ReadByte();
        ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        e1.Dispose();
        e2.Dispose();
        a1.Dispose();
        a2.Dispose();
        cr.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// This test opens two files from a compound stream and verifies that their file positions are
    /// independent of each other.
    /// </summary>
    public virtual void TestRandomAccessClones()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.Directory cr = CreateLargeCFS(dir);
        // Open two files
        IndexInput e1 = cr.OpenInput("_123.f11", NewIOContext(Random()));
        IndexInput e2 = cr.OpenInput("_123.f3", NewIOContext(Random()));
        IndexInput a1 = e1.Clone();
        IndexInput a2 = e2.Clone();
        // Seek the first pair
        e1.Seek(100);
        a1.Seek(100);
        AssertEquals(100, e1.GetFilePointer());
        AssertEquals(100, a1.GetFilePointer());
        byte be1 = e1.ReadByte();
        byte ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        // Now seek the second pair
        e2.Seek(1027);
        a2.Seek(1027);
        AssertEquals(1027, e2.GetFilePointer());
        AssertEquals(1027, a2.GetFilePointer());
        byte be2 = e2.ReadByte();
        byte ba2 = a2.ReadByte();
        AssertEquals(be2, ba2);
        // Now make sure the first one didn't move
        AssertEquals(101, e1.GetFilePointer());
        AssertEquals(101, a1.GetFilePointer());
        be1 = e1.ReadByte();
        ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        // Now more the first one again, past the buffer length
        e1.Seek(1910);
        a1.Seek(1910);
        AssertEquals(1910, e1.GetFilePointer());
        AssertEquals(1910, a1.GetFilePointer());
        be1 = e1.ReadByte();
        ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        // Now make sure the second set didn't move
        AssertEquals(1028, e2.GetFilePointer());
        AssertEquals(1028, a2.GetFilePointer());
        be2 = e2.ReadByte();
        ba2 = a2.ReadByte();
        AssertEquals(be2, ba2);
        // Move the second set back, again cross the buffer size
        e2.Seek(17);
        a2.Seek(17);
        AssertEquals(17, e2.GetFilePointer());
        AssertEquals(17, a2.GetFilePointer());
        be2 = e2.ReadByte();
        ba2 = a2.ReadByte();
        AssertEquals(be2, ba2);
        // Finally, make sure the first set didn't move
        // Now make sure the first one didn't move
        AssertEquals(1911, e1.GetFilePointer());
        AssertEquals(1911, a1.GetFilePointer());
        be1 = e1.ReadByte();
        ba1 = a1.ReadByte();
        AssertEquals(be1, ba1);
        e1.Dispose();
        e2.Dispose();
        a1.Dispose();
        a2.Dispose();
        cr.Dispose();
        dir.Dispose();
    }

    public virtual void TestFileNotFound()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.Directory cr = CreateLargeCFS(dir);
        // Open bogus file
        ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            cr.OpenInput("bogus", NewIOContext(Random()));
        }));
        cr.Dispose();
        dir.Dispose();
    }

    public virtual void TestReadPastEOF()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.Directory cr = CreateLargeCFS(dir);
        IndexInput @is = cr.OpenInput("_123.f2", NewIOContext(Random()));
        @is.Seek(@is.Length() - 10);
        byte[] b = new byte[100];
        @is.ReadBytes(b, 0, 10);
        // Single byte read past end of file
        ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            @is.ReadByte();
        }));
        @is.Seek(@is.Length() - 10);
        // Block read past end of file
        ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            @is.ReadBytes(b, 0, 50);
        }));
        @is.Dispose();
        cr.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Returns a new fake segment
    /// </summary>
    protected static Org.Apache.Lucene.Index.SegmentInfo NewSegmentInfo(Org.Apache.Lucene.Store.Directory dir, string name)
    {
        Org.Apache.Lucene.Util.Version minVersion = Random().NextBoolean() ? null : Version.LATEST;
        return new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, minVersion, name, 10000, false, false, Codec.GetDefault(), Collections.EmptyMap(), StringHelper.RandomId(), Collections.EmptyMap(), null);
    }

    /// <summary>
    /// Creates a file of the specified size with random data.
    /// </summary>
    protected static void CreateRandomFile(Org.Apache.Lucene.Store.Directory dir, string name, int size, byte[] segId)
    {
        Random rnd = Random();
        using (Org.Apache.Lucene.Store.IndexOutput os = dir.CreateOutput(name, NewIOContext(Random())))
        {
            CodecUtil.WriteIndexHeader(os, "Foo", 0, segId, "suffix");
            for (int i = 0; i < size; i++)
            {
                byte b = (byte)(rnd.NextInt(256));
                os.WriteByte(b);
            }

            CodecUtil.WriteFooter(os);
        }
    }

    /// <summary>
    /// Creates a file of the specified size with sequential data. The first byte is written as the
    /// start byte provided. All subsequent bytes are computed as start + offset where offset is the
    /// number of the byte.
    /// </summary>
    protected static void CreateSequenceFile(Org.Apache.Lucene.Store.Directory dir, string name, byte start, int size, byte[] segID, string segSuffix)
    {
        using (Org.Apache.Lucene.Store.IndexOutput os = dir.CreateOutput(name, NewIOContext(Random())))
        {
            CodecUtil.WriteIndexHeader(os, "Foo", 0, segID, segSuffix);
            for (int i = 0; i < size; i++)
            {
                os.WriteByte(start);
                start++;
            }

            CodecUtil.WriteFooter(os);
        }
    }

    protected static void AssertSameStreams(string msg, IndexInput expected, IndexInput test)
    {
        AssertNotNull(msg + " null expected", expected);
        AssertNotNull(msg + " null test", test);
        AssertEquals(msg + " length", expected.Length(), test.Length());
        AssertEquals(msg + " position", expected.GetFilePointer(), test.GetFilePointer());
        byte[] expectedBuffer = new byte[512];
        byte[] testBuffer = new byte[expectedBuffer.Length];
        long remainder = expected.Length() - expected.GetFilePointer();
        while (remainder > 0)
        {
            int readLen = (int)(Math.Min(remainder, expectedBuffer.Length));
            expected.ReadBytes(expectedBuffer, 0, readLen);
            test.ReadBytes(testBuffer, 0, readLen);
            AssertEqualArrays(msg + ", remainder " + remainder, expectedBuffer, testBuffer, 0, readLen);
            remainder -= readLen;
        }
    }

    protected static void AssertSameStreams(string msg, IndexInput expected, IndexInput actual, long seekTo)
    {
        if (seekTo >= 0 && seekTo < expected.Length())
        {
            expected.Seek(seekTo);
            actual.Seek(seekTo);
            AssertSameStreams(msg + ", seek(mid)", expected, actual);
        }
    }

    protected static void AssertSameSeekBehavior(string msg, IndexInput expected, IndexInput actual)
    {
        // seek to 0
        long point = 0;
        AssertSameStreams(msg + ", seek(0)", expected, actual, point);
        // seek to middle
        point = expected.Length() / 2L;
        AssertSameStreams(msg + ", seek(mid)", expected, actual, point);
        // seek to end - 2
        point = expected.Length() - 2;
        AssertSameStreams(msg + ", seek(end-2)", expected, actual, point);
        // seek to end - 1
        point = expected.Length() - 1;
        AssertSameStreams(msg + ", seek(end-1)", expected, actual, point);
        // seek to the end
        point = expected.Length();
        AssertSameStreams(msg + ", seek(end)", expected, actual, point);
        // seek past end
        point = expected.Length() + 1;
        AssertSameStreams(msg + ", seek(end+1)", expected, actual, point);
    }

    protected static void AssertEqualArrays(string msg, byte[] expected, byte[] test, int start, int len)
    {
        AssertNotNull(msg + " null expected", expected);
        AssertNotNull(msg + " null test", test);
        for (int i = start; i < len; i++)
        {
            AssertEquals(msg + " " + i, expected[i], test[i]);
        }
    }

    /// <summary>
    /// Setup a large compound file with a number of components, each of which is a sequential file (so
    /// that we can easily tell that we are reading in the right byte). The methods sets up 20 files -
    /// _123.0 to _123.19, the size of each file is 1000 bytes.
    /// </summary>
    protected static Org.Apache.Lucene.Store.Directory CreateLargeCFS(Org.Apache.Lucene.Store.Directory dir)
    {
        IList<string> files = new List();
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        for (int i = 0; i < 20; i++)
        {
            CreateSequenceFile(dir, "_123.f" + i, (byte)(0), 2000, si.GetId(), "suffix");
            files.Add("_123.f" + i);
        }

        si.SetFiles(files);
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        return cfs;
    }

    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document doc)
    {
        doc.Add(new StoredField("foobar", TestUtil.RandomSimpleString(Random())));
    }

    public override void TestMergeStability()
    {
        AssumeTrue("test does not work with CFS", true);
    }

    // LUCENE-6311: make sure the resource name inside a compound file confesses that it's inside a
    // compound file
    public virtual void TestResourceNameInsideCompoundFile()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string subFile = "_123.xyz";
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        CreateSequenceFile(dir, subFile, (byte)(0), 10, si.GetId(), "suffix");
        si.SetFiles(Collections.SingletonList(subFile));
        si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT);
        Org.Apache.Lucene.Store.Directory cfs = si.GetCodec().CompoundFormat().GetCompoundReader(dir, si, IOContext.DEFAULT);
        IndexInput @in = cfs.OpenInput(subFile, IOContext.DEFAULT);
        string desc = @in.ToString();
        AssertTrue("resource description hides that it's inside a compound file: " + desc, desc.Contains("[slice=" + subFile + "]"));
        cfs.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingCodecHeadersAreCaught()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string subFile = "_123.xyz";
        // missing codec header
        using (Org.Apache.Lucene.Store.IndexOutput os = dir.CreateOutput(subFile, NewIOContext(Random())))
        {
            for (int i = 0; i < 1024; i++)
            {
                os.WriteByte((byte)(i));
            }
        }

        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        si.SetFiles(Collections.SingletonList(subFile));
        Exception e = ExpectThrows(typeof(Org.Apache.Lucene.Index.CorruptIndexException), (() => si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT)));
        AssertTrue(e.GetMessage().Contains("codec header mismatch"));
        dir.Dispose();
    }

    public virtual void TestCorruptFilesAreCaught()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string subFile = "_123.xyz";
        // wrong checksum
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        using (Org.Apache.Lucene.Store.IndexOutput os = dir.CreateOutput(subFile, NewIOContext(Random())))
        {
            CodecUtil.WriteIndexHeader(os, "Foo", 0, si.GetId(), "suffix");
            for (int i = 0; i < 1024; i++)
            {
                os.WriteByte((byte)(i));
            }

            // write footer w/ wrong checksum
            CodecUtil.WriteBEInt(os, CodecUtil.FOOTER_MAGIC);
            CodecUtil.WriteBEInt(os, 0);
            long checksum = os.GetChecksum();
            CodecUtil.WriteBELong(os, checksum + 1);
        }

        si.SetFiles(Collections.SingletonList(subFile));
        Exception e = ExpectThrows(typeof(Org.Apache.Lucene.Index.CorruptIndexException), (() => si.GetCodec().CompoundFormat().Write(dir, si, IOContext.DEFAULT)));
        AssertTrue(e.GetMessage().Contains("checksum failed (hardware problem?)"));
        dir.Dispose();
    }

    public virtual void TestCheckIntegrity()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string subFile = "_123.xyz";
        Org.Apache.Lucene.Index.SegmentInfo si = NewSegmentInfo(dir, "_123");
        using (Org.Apache.Lucene.Store.IndexOutput os = dir.CreateOutput(subFile, NewIOContext(Random())))
        {
            CodecUtil.WriteIndexHeader(os, "Foo", 0, si.GetId(), "suffix");
            for (int i = 0; i < 1024; i++)
            {
                os.WriteByte((byte)(i));
            }

            CodecUtil.WriteBEInt(os, CodecUtil.FOOTER_MAGIC);
            CodecUtil.WriteBEInt(os, 0);
            long checksum = os.GetChecksum();
            CodecUtil.WriteBELong(os, checksum);
        }

        si.SetFiles(Collections.SingletonList(subFile));
        FileTrackingDirectoryWrapper writeTrackingDir = new FileTrackingDirectoryWrapper(dir);
        si.GetCodec().CompoundFormat().Write(writeTrackingDir, si, IOContext.DEFAULT);
        HashSet<string> createdFiles = writeTrackingDir.GetFiles();
        ReadBytesDirectoryWrapper readTrackingDir = new ReadBytesDirectoryWrapper(dir);
        CompoundDirectory compoundDir = si.GetCodec().CompoundFormat().GetCompoundReader(readTrackingDir, si, IOContext.DEFAULT);
        compoundDir.CheckIntegrity();
        Dictionary<string, FixedBitSet> readBytes = readTrackingDir.GetReadBytes();
        AssertEquals(createdFiles, readBytes.KeySet());
        foreach (KeyValuePair<string, FixedBitSet> entry in readBytes.EntrySet())
        {
            string file = entry.GetKey();
            FixedBitSet set = entry.GetValue().Clone();
            set.Flip(0, set.Length());
            int next = set.NextSetBit(0);
            AssertEquals("Byte at offset " + next + " of " + file + " was not read", DocIdSetIterator.NO_MORE_DOCS, next);
        }

        compoundDir.Dispose();
        dir.Dispose();
    }
}