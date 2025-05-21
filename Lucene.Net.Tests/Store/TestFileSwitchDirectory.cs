using Org.Apache.Lucene.Codecs.Lucene90.Compressing;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Mockfile;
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

namespace Org.Apache.Lucene.Store;
public class TestFileSwitchDirectory : BaseDirectoryTestCase
{
    /// <summary>
    /// Test if writing doc stores to disk and everything else to ram works.
    /// </summary>
    public virtual void TestBasic()
    {
        HashSet<string> fileExtensions = new HashSet();
        fileExtensions.Add(Lucene90CompressingStoredFieldsWriter.FIELDS_EXTENSION);
        fileExtensions.Add("fdx");
        fileExtensions.Add("fdm");
        MockDirectoryWrapper primaryDir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        // only part of an index
        primaryDir.SetCheckIndexOnClose(false);
        MockDirectoryWrapper secondaryDir = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        // only part of an index
        secondaryDir.SetCheckIndexOnClose(false);
        FileSwitchDirectory fsd = new FileSwitchDirectory(fileExtensions, primaryDir, secondaryDir, true);
        // for now we wire the default codec because we rely upon its specific impl
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(fsd, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy(false)).SetCodec(TestUtil.GetDefaultCodec()).SetUseCompoundFile(false));
        TestIndexWriterReader.CreateIndexNoClose(true, "ram", writer);
        IndexReader reader = DirectoryReader.Open(writer);
        AssertEquals(100, reader.MaxDoc());
        writer.Commit();
        // we should see only fdx,fdt files here
        string[] files = primaryDir.ListAll();
        AssertTrue(files.Length > 0);
        foreach (string file in files)
        {
            string ext = FileSwitchDirectory.GetExtension(file);
            AssertTrue(fileExtensions.Contains(ext));
        }

        files = secondaryDir.ListAll();
        AssertTrue(files.Length > 0);
        // we should not see fdx,fdt files here
        foreach (string file in files)
        {
            string ext = FileSwitchDirectory.GetExtension(file);
            AssertFalse(fileExtensions.Contains(ext));
        }

        reader.Dispose();
        writer.Dispose();
        files = fsd.ListAll();
        foreach (string file in files)
        {
            AssertNotNull(file);
        }

        fsd.Dispose();
    }

    private Org.Apache.Lucene.Store.Directory NewFSSwitchDirectory(HashSet<string> primaryExtensions)
    {
        System.IO.DirectoryInfo primDir = CreateTempDir("foo");
        System.IO.DirectoryInfo secondDir = CreateTempDir("bar");
        return NewFSSwitchDirectory(primDir, secondDir, primaryExtensions);
    }

    private Org.Apache.Lucene.Store.Directory NewFSSwitchDirectory(System.IO.DirectoryInfo aDir, System.IO.DirectoryInfo bDir, HashSet<string> primaryExtensions)
    {
        Org.Apache.Lucene.Store.Directory a = new NIOFSDirectory(aDir);
        Org.Apache.Lucene.Store.Directory b = new NIOFSDirectory(bDir);
        return new FileSwitchDirectory(primaryExtensions, a, b, true);
    }

    // LUCENE-3380 -- make sure we get exception if the directory really does not exist.
    public override void TestNoDir()
    {
        System.IO.DirectoryInfo primDir = CreateTempDir("foo");
        System.IO.DirectoryInfo secondDir = CreateTempDir("bar");
        Org.Apache.Lucene.Store.Directory dir = NewFSSwitchDirectory(primDir, secondDir, Collections.EmptySet());
        ExpectThrows(typeof(IndexNotFoundException), (() => DirectoryReader.Open(dir)));
        dir.Dispose();
    }

    public virtual void TestRenameTmpFile()
    {
        using (Org.Apache.Lucene.Store.Directory directory = GetDirectory(CreateTempDir()))
        {
            string name;
            using (Org.Apache.Lucene.Store.IndexOutput @out = directory.CreateTempOutput("foo.cfs", "", IOContext.DEFAULT))
            {
                @out.WriteInt(1);
                name = @out.GetName();
            }

            AssertEquals(1, DummyArrays.Stream(directory.ListAll()).Filter(((f) => f.Equals(name))).Count());
            AssertEquals(0, DummyArrays.Stream(directory.ListAll()).Filter(((f) => f.Equals("foo.cfs"))).Count());
            directory.Rename(name, "foo.cfs");
            AssertEquals(1, DummyArrays.Stream(directory.ListAll()).Filter(((f) => f.Equals("foo.cfs"))).Count());
            AssertEquals(0, DummyArrays.Stream(directory.ListAll()).Filter(((f) => f.Equals(name))).Count());
        }

        using (Org.Apache.Lucene.Store.Directory directory = NewFSSwitchDirectory(Collections.Singleton("bar")))
        {
            string brokenName;
            using (Org.Apache.Lucene.Store.IndexOutput @out = directory.CreateTempOutput("foo", "bar", IOContext.DEFAULT))
            {
                @out.WriteInt(1);
                brokenName = @out.GetName();
            }

            AtomicMoveNotSupportedException exception = ExpectThrows(typeof(AtomicMoveNotSupportedException), (() => directory.Rename(brokenName, "foo.bar")));
            AssertEquals("foo_bar_0.tmp -> foo.bar: source and dest are in different directories", exception.GetMessage());
        }
    }

    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        HashSet<string> extensions = new HashSet();
        if (Random().NextBoolean())
        {
            extensions.Add("cfs");
        }

        if (Random().NextBoolean())
        {
            extensions.Add("prx");
        }

        if (Random().NextBoolean())
        {
            extensions.Add("frq");
        }

        if (Random().NextBoolean())
        {
            extensions.Add("tip");
        }

        if (Random().NextBoolean())
        {
            extensions.Add("tim");
        }

        if (Random().NextBoolean())
        {
            extensions.Add("del");
        }

        return NewFSSwitchDirectory(extensions);
    }

    public virtual void TestDeleteAndList()
    {
        // relies on windows semantics
        System.IO.DirectoryInfo path = CreateTempDir();
        AssumeFalse("Irony we seem to not emulate windows well enough", Constants.WINDOWS);
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        System.IO.DirectoryInfo indexPath = provider.WrapPath(path);
        using (FileSwitchDirectory dir = new FileSwitchDirectory(Collections.Singleton("tim"), new NIOFSDirectory(indexPath), new NIOFSDirectory(indexPath), true))
        {
            dir.CreateOutput("foo.tim", IOContext.DEFAULT).Dispose();
            Func<string[], long> stripExtra = ((array) => DummyArrays.Stream(array).Filter(((f) => f.StartsWith("extra") == false)).Count());
            using (IndexInput indexInput = dir.OpenInput("foo.tim", IOContext.DEFAULT))
            {
                if (!(indexInput != null))
                    Debug.Fail("indexInput!=null");
                dir.DeleteFile("foo.tim");
                AssertEquals(1, dir.GetPrimaryDir().GetPendingDeletions().Count);
                AssertEquals(1, dir.GetPendingDeletions().Count);
                AssertEquals(0, stripExtra.Apply(dir.ListAll()).IntValue());
                AssertEquals(0, stripExtra.Apply(dir.GetPrimaryDir().ListAll()).IntValue());
                AssertEquals(1, stripExtra.Apply(dir.GetSecondaryDir().ListAll()).IntValue());
            }

            AssertEquals(0, dir.GetPrimaryDir().GetPendingDeletions().Count);
            AssertEquals(0, dir.GetPendingDeletions().Count);
            AssertEquals(0, stripExtra.Apply(dir.ListAll()).IntValue());
            AssertEquals(0, stripExtra.Apply(dir.GetPrimaryDir().ListAll()).IntValue());
            AssertEquals(0, stripExtra.Apply(dir.GetSecondaryDir().ListAll()).IntValue());
        }
    }
}