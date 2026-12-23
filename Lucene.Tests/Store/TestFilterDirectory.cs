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
using System.Reflection;

namespace Lucene.Store;
public class TestFilterDirectory : BaseDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return new AnonymousFilterDirectory(new ByteBuffersDirectory());
    }

    class AnonymousFilterDirectory : FilterDirectory
    {
        public AnonymousFilterDirectory(Store.Directory @in) : base(@in)
        {
        }
    }

    public virtual void TestOverrides()
    {
        // verify that all methods of Directory are overridden by FilterDirectory,
        // except those under the 'exclude' list
        HashSet<System.Reflection.MethodInfo> exclude = new HashSet<System.Reflection.MethodInfo>();
        exclude.Add(typeof(Lucene.Store.Directory).GetMethod("OpenChecksumInput", typeof(string)));
        AssertFalse(exclude.Contains(null));
        foreach (MethodInfo m in typeof(FilterDirectory).GetMethods())
        {
            if (m.DeclaringType == typeof(Lucene.Store.Directory))
            {
                AssertTrue("method " + m.Name + " not overridden!", exclude.Any(e => e.HasSameMetadataDefinitionAs(m)));
            }
        }
    }

    public virtual void TestCopyFromDelegates()
    {
        using (Lucene.Store.Directory srcDir = new ByteBuffersDirectory())
        using (Lucene.Store.Directory destDir = new ByteBuffersDirectory())
        {
            using (Lucene.Store.IndexOutput @out = srcDir.CreateOutput("test.txt", Lucene.Store.IOContext.DEFAULT))
            {
                @out.WriteString("hello");
            }

            bool[] delegated = new[] { false };
            FilterDirectory wrappedDestDir = new AnonymousFilterDirectory2(delegated, destDir);
            FilterDirectory filterDestDir = new AnonymousFilterDirectory3(wrappedDestDir);
            filterDestDir.CopyFrom(srcDir, "test.txt", "copied.txt", Lucene.Store.IOContext.DEFAULT);
            AssertTrue("copyFrom should delegate to wrapped directory", delegated[0]);
            AssertTrue(SlowFileExists(destDir, "copied.txt"));
            using (IndexInput @in = destDir.OpenInput("copied.txt", Lucene.Store.IOContext.DEFAULT))
            {
                AssertEquals("hello", @in.ReadString());
            }
        }
    }

    private sealed class AnonymousFilterDirectory2(bool[] delegated, Lucene.Store.Directory destDir) : FilterDirectory(destDir)
    {
        public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
        {
            delegated[0] = true;
            @in.CopyFrom(from, src, dest, context);
        }
    }

    private sealed class AnonymousFilterDirectory3(FilterDirectory wrappedDestDir) : FilterDirectory(wrappedDestDir)
    {
    }

    public virtual void TestUnwrap()
    {
        Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir());
        FilterDirectory dir2 = new AnonymousFilterDirectory(dir);
        AssertEquals(dir, dir2.GetDelegate());
        AssertEquals(dir, FilterDirectory.Unwrap(dir2));
        dir2.Dispose();
    }

}