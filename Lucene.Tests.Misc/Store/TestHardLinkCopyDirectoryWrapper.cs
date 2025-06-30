using Lucene.Codecs;
using Lucene.Store;
using Lucene.Tests.Mockfile;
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

namespace Lucene.Misc.Store;
public class TestHardLinkCopyDirectoryWrapper : BaseDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo file)
    {
        Lucene.Store.Directory open;
        if (Random().NextBoolean())
        {
            open = new ByteBuffersDirectory();
        }
        else
        {
            open = FSDirectory.Open(file);
        }

        return new HardlinkCopyDirectoryWrapper(open);
    }

    /// <summary>
    /// Tests that we use hardlinks if possible on Directory#copyFrom
    /// </summary>
    public virtual void TestCopyHardLinks()
    {
        System.IO.DirectoryInfo tempDir = CreateTempDir();
        System.IO.DirectoryInfo dir_1 = tempDir.Resolve("dir_1");
        System.IO.DirectoryInfo dir_2 = tempDir.Resolve("dir_2");
        Files.CreateDirectories(dir_1);
        Files.CreateDirectories(dir_2);
        Lucene.Store.Directory luceneDir_1 = NewFSDirectory(dir_1);
        Lucene.Store.Directory luceneDir_2 = NewFSDirectory(dir_2);
        try
        {
            using (Lucene.Store.IndexOutput output = luceneDir_1.CreateOutput("foo.bar", IOContext.DEFAULT))
            {
                CodecUtil.WriteHeader(output, "foo", 0);
                output.WriteString("hey man, nice shot!");
                CodecUtil.WriteFooter(output);
            }

            // In case luceneDir_1 has an NRTCachingDirectory
            luceneDir_1.Sync(Collections.Singleton("foo.bar"));
            try
            {
                Files.CreateLink(tempDir.Resolve("test"), dir_1.Resolve("foo.bar"));
                BasicFileAttributes destAttr = Files.ReadAttributes(tempDir.Resolve("test"), typeof(BasicFileAttributes));
                BasicFileAttributes sourceAttr = Files.ReadAttributes(dir_1.Resolve("foo.bar"), typeof(BasicFileAttributes));
                AssumeTrue("hardlinks are not supported", destAttr.FileKey() != null && destAttr.FileKey().Equals(sourceAttr.FileKey()));
            }
            catch (NotSupportedException ex)
            {
                AssumeFalse("hardlinks are not supported", true);
            }

            HardlinkCopyDirectoryWrapper wrapper = new HardlinkCopyDirectoryWrapper(luceneDir_2);
            wrapper.CopyFrom(luceneDir_1, "foo.bar", "bar.foo", IOContext.DEFAULT);
            AssertTrue(Files.Exists(dir_2.Resolve("bar.foo")));
            BasicFileAttributes destAttr = Files.ReadAttributes(dir_2.Resolve("bar.foo"), typeof(BasicFileAttributes));
            BasicFileAttributes sourceAttr = Files.ReadAttributes(dir_1.Resolve("foo.bar"), typeof(BasicFileAttributes));
            AssertEquals(destAttr.FileKey(), sourceAttr.FileKey());
            using (Lucene.Store.ChecksumIndexInput indexInput = wrapper.OpenChecksumInput("bar.foo"))
            {
                CodecUtil.CheckHeader(indexInput, "foo", 0, 0);
                AssertEquals("hey man, nice shot!", indexInput.ReadString());
                CodecUtil.CheckFooter(indexInput);
            }
        }
        finally
        {
            // close them in a finally block we might run into an assume here
            IOUtils.Dispose(luceneDir_1, luceneDir_2);
        }
    }

    public virtual void TestRenameWithHardLink()
    {
        // irony: currently we don't emulate windows well enough to work on windows!
        AssumeFalse("windows is not supported", Constants.WINDOWS);
        System.IO.DirectoryInfo path = CreateTempDir();
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        Lucene.Store.Directory dir1 = new NIOFSDirectory(provider.WrapPath(path));
        Lucene.Store.Directory dir2 = new NIOFSDirectory(provider.WrapPath(path.Resolve("link")));
        Lucene.Store.IndexOutput target = dir1.CreateOutput("target.txt", IOContext.DEFAULT);
        target.WriteInt(1);
        target.Dispose();
        HardlinkCopyDirectoryWrapper wrapper = new HardlinkCopyDirectoryWrapper(dir2);
        wrapper.CopyFrom(dir1, "target.txt", "link.txt", IOContext.DEFAULT);
        Lucene.Store.IndexOutput source = dir1.CreateOutput("source.txt", IOContext.DEFAULT);
        source.WriteInt(2);
        source.Dispose();
        IndexInput link = dir2.OpenInput("link.txt", IOContext.DEFAULT);
        // Rename while opening a hard-link file
        dir1.Rename("source.txt", "target.txt");
        link.Dispose();
        IndexInput @in = dir1.OpenInput("target.txt", IOContext.DEFAULT);
        AssertEquals(2, @in.ReadInt());
        @in.Dispose();
        IOUtils.Dispose(dir1, dir2);
    }
}