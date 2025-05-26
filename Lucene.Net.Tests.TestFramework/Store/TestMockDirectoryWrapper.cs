using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
public class TestMockDirectoryWrapper : BaseDirectoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        MockDirectoryWrapper dir;
        if (Random().NextBoolean())
        {
            dir = NewMockDirectory();
        }
        else
        {
            dir = NewMockFSDirectory(path);
        }

        return dir;
    }

    // we wrap the directory in slow stuff, so only run nightly
    public override void TestThreadSafetyInListAll()
    {
        base.TestThreadSafetyInListAll();
    }

    public virtual void TestDiskFull()
    {
        // test writeBytes
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.SetMaxSizeInBytes(3);
        byte[] bytes = new byte[]
        {
            1,
            2
        };
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT);
        // first write should succeed
        @out.WriteBytes(bytes, bytes.Length);
        // close() to ensure the written bytes are not buffered and counted
        // against the directory size
        @out.Dispose();
        Org.Apache.Lucene.Store.IndexOutput out2 = dir.CreateOutput("bar", IOContext.DEFAULT);
        ExpectThrows(typeof(System.IO.IOException), (() => out2.WriteBytes(bytes, bytes.length)));
        out2.Dispose();
        dir.Dispose();
        // test copyBytes
        dir = NewMockDirectory();
        dir.SetMaxSizeInBytes(3);
        @out = dir.CreateOutput("foo", IOContext.DEFAULT);
        // first copy should succeed
        @out.CopyBytes(new ByteArrayDataInput(bytes), bytes.Length);
        // close() to ensure the written bytes are not buffered and counted
        // against the directory size
        @out.Dispose();
        Org.Apache.Lucene.Store.IndexOutput out3 = dir.CreateOutput("bar", IOContext.DEFAULT);
        ExpectThrows(typeof(System.IO.IOException), (() => out3.CopyBytes(new ByteArrayDataInput(bytes), bytes.length)));
        out3.Dispose();
        dir.Dispose();
    }

    public virtual void TestMDWinsideOfMDW()
    {
        // add MDW inside another MDW
        Org.Apache.Lucene.Store.Directory dir = new MockDirectoryWrapper(Random(), NewMockDirectory());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 20; i++)
        {
            iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        iw.Commit();
        iw.Dispose();
        dir.Dispose();
    }

    // just shields the wrapped directory from being closed
    private class PreventCloseDirectoryWrapper : FilterDirectory
    {
        public PreventCloseDirectoryWrapper(Org.Apache.Lucene.Store.Directory @in) : base(@in)
        {
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestCorruptOnCloseIsWorkingFSDir()
    {
        System.IO.DirectoryInfo path = CreateTempDir();
        using (Org.Apache.Lucene.Store.Directory dir = NewFSDirectory(path))
        {
            TestCorruptOnCloseIsWorking(dir);
        }
    }

    public virtual void TestCorruptOnCloseIsWorkingOnByteBuffersDirectory()
    {
        using (Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory())
        {
            TestCorruptOnCloseIsWorking(dir);
        }
    }

    private void TestCorruptOnCloseIsWorking(Org.Apache.Lucene.Store.Directory dir)
    {
        dir = new PreventCloseDirectoryWrapper(dir);
        using (MockDirectoryWrapper wrapped = new MockDirectoryWrapper(Random(), dir))
        {
            // otherwise MDW sometimes randomly leaves the file intact and we'll see false test failures:
            wrapped.alwaysCorrupt = true;
            // MDW will only try to corrupt things if it sees an index:
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            iw.AddDocument(new Org.Apache.Lucene.Document.Document());
            iw.Dispose();
            // not sync'd!
            using (Org.Apache.Lucene.Store.IndexOutput @out = wrapped.CreateOutput("foo", IOContext.DEFAULT))
            {
                for (int i = 0; i < 100; i++)
                {
                    @out.WriteInt(i);
                }
            } // MDW.close now corrupts our unsync'd file (foo):
        }

        bool changed = false;
        IndexInput @in = null;
        try
        {
            @in = dir.OpenInput("foo", IOContext.DEFAULT);
        }
        catch (System.IO.FileNotFoundException fnfe)
        {
            // ok
            changed = true;
        }
        catch (FileNotFoundException fnfe)
        {
            // ok
            changed = true;
        }

        if (@in != null)
        {
            for (int i = 0; i < 100; i++)
            {
                int x;
                try
                {
                    x = @in.ReadInt();
                }
                catch (System.IO.EndOfStreamException eofe)
                {
                    changed = true;
                    break;
                }

                if (x != i)
                {
                    changed = true;
                    break;
                }
            }

            @in.Dispose();
        }

        AssertTrue("MockDirectoryWrapper on dir=" + dir + " failed to corrupt an unsync'd file", changed);
    }

    public virtual void TestAbuseClosedIndexInput()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT);
        @out.WriteByte((byte)(42));
        @out.Dispose();
        IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT);
        @in.Dispose();
        ExpectThrows(typeof(Exception), @in.ReadByte());
        dir.Dispose();
    }

    public virtual void TestAbuseCloneAfterParentClosed()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT);
        @out.WriteByte((byte)(42));
        @out.Dispose();
        IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT);
        IndexInput clone = @in.Clone();
        @in.Dispose();
        ExpectThrows(typeof(Exception), clone.ReadByte());
        dir.Dispose();
    }

    public virtual void TestAbuseCloneOfCloneAfterParentClosed()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT);
        @out.WriteByte((byte)(42));
        @out.Dispose();
        IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT);
        IndexInput clone1 = @in.Clone();
        IndexInput clone2 = clone1.Clone();
        @in.Dispose();
        ExpectThrows(typeof(Exception), clone2.ReadByte());
        dir.Dispose();
    }
}