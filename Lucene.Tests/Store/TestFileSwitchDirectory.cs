using Lucene.Codecs.Lucene90.Compressing;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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
public class TestFileSwitchDirectory : BaseDirectoryTestCase
{
    /// <summary>
    /// Test if writing doc stores to disk and everything else to ram works.
    /// </summary>
    public virtual void TestBasic()
    {
        HashSet<string> fileExtensions = new HashSet<string>();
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
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(fsd, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetCodec(TestUtil.GetDefaultCodec()).SetUseCompoundFile(false));
        writer.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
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

    private Lucene.Store.Directory NewFSSwitchDirectory(ISet<string> primaryExtensions)
    {
        System.IO.FileSystemInfo primDir = CreateTempDir("foo");
        System.IO.FileSystemInfo secondDir = CreateTempDir("bar");
        return NewFSSwitchDirectory(primDir, secondDir, primaryExtensions);
    }

    private Lucene.Store.Directory NewFSSwitchDirectory(System.IO.FileSystemInfo aDir, System.IO.FileSystemInfo bDir, ISet<string> primaryExtensions)
    {
        Lucene.Store.Directory a = new NIOFSDirectory(aDir);
        Lucene.Store.Directory b = new NIOFSDirectory(bDir);
        return new FileSwitchDirectory(primaryExtensions, a, b, true);
    }

    // LUCENE-3380 -- make sure we get exception if the directory really does not exist.
    public override void TestNoDir()
    {
        System.IO.FileSystemInfo primDir = CreateTempDir("foo");
        System.IO.FileSystemInfo secondDir = CreateTempDir("bar");
        Lucene.Store.Directory dir = NewFSSwitchDirectory(primDir, secondDir, Collections.EmptySet<string>());
        ExpectThrows<IndexNotFoundException>(typeof(IndexNotFoundException), (() => DirectoryReader.Open(dir)));
        dir.Dispose();
    }

    public virtual void TestRenameTmpFile()
    {
        using (Lucene.Store.Directory directory = GetDirectory(CreateTempDir()))
        {
            string name;
            using (Lucene.Store.IndexOutput @out = directory.CreateTempOutput("foo.cfs", "", IOContext.DEFAULT))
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

        using (Lucene.Store.Directory directory = NewFSSwitchDirectory(Collections.Singleton("bar")))
        {
            string brokenName;
            using (Lucene.Store.IndexOutput @out = directory.CreateTempOutput("foo", "bar", IOContext.DEFAULT))
            {
                @out.WriteInt(1);
                brokenName = @out.GetName();
            }

            AtomicMoveNotSupportedException exception = ExpectThrows<AtomicMoveNotSupportedException>(typeof(AtomicMoveNotSupportedException), (() => directory.Rename(brokenName, "foo.bar")));
            AssertEquals("foo_bar_0.tmp -> foo.bar: source and dest are in different directories", exception.GetMessage());
        }
    }

    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        HashSet<string> extensions = new HashSet<string>();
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
        System.IO.FileSystemInfo path = CreateTempDir();
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        System.IO.FileSystemInfo indexPath = provider.WrapPath(path);
        using (FileSwitchDirectory dir = new FileSwitchDirectory(Collections.Singleton("tim"), new NIOFSDirectory(indexPath), new NIOFSDirectory(indexPath), true))
        {
            dir.CreateOutput("foo.tim", IOContext.DEFAULT).Dispose();
            Func<string[], long> stripExtra = ((array) => DummyArrays.Stream(array).Filter(((f) => f.StartsWith("extra") == false)).Count());
            using (IndexInput indexInput = dir.OpenInput("foo.tim", IOContext.DEFAULT))
            {
                if (Asserts.Enabled && !(indexInput != null))
                    throw new InvalidOperationException("indexInput!=null");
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