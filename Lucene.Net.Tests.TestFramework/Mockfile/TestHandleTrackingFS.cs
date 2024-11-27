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

namespace Lucene.Tests.Mockfile;
public class TestHandleTrackingFS : MockFileSystemTestCase
{
    protected override System.IO.DirectoryInfo Wrap(System.IO.DirectoryInfo path)
    {
        LeakFS provider = new LeakFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test that the delegate gets closed on exception in HandleTrackingFS#onClose
    /// </summary>
    public virtual void TestOnCloseThrowsException()
    {
        System.IO.DirectoryInfo path = Wrap(CreateTempDir()); // we are using LeakFS under the hood if we don't get closed the test
        // fails
        HandleTrackingFS provider = new AnonymousHandleTrackingFS("test://", path.GetFileSystem());
        System.IO.DirectoryInfo dir = provider.WrapPath(path);
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("somefile"));
        file.Write(5);
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), file.Dispose);
        SeekableByteChannel channel = Files.NewByteChannel(dir.Resolve("somefile"));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), channel.Dispose);
        System.IO.Stream stream = Files.NewInputStream(dir.Resolve("somefile"));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), stream.Dispose);
        DirectoryStream<System.IO.DirectoryInfo> dirStream = Files.NewDirectoryStream(dir);
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), dirStream.Dispose);
    }

    private sealed class AnonymousHandleTrackingFS : HandleTrackingFS
    {
        public AnonymousHandleTrackingFS(string scheme, FileSystem @delegate) : base(scheme, @delegate)
        {
        }

        protected override void OnClose(System.IO.DirectoryInfo path, object stream)
        {
            throw new System.IO.IOException("boom");
        }

        protected override void OnOpen(System.IO.DirectoryInfo path, object stream)
        {
        }
    }

    /// <summary>
    /// Test that the delegate gets closed on exception in HandleTrackingFS#onOpen
    /// </summary>
    public virtual void TestOnOpenThrowsException()
    {
        System.IO.DirectoryInfo path = Wrap(CreateTempDir()); // we are using LeakFS under the hood if we don't get closed the test
        // fails
        HandleTrackingFS provider = new AnonymousHandleTrackingFS1("test://", path.GetFileSystem());
        System.IO.DirectoryInfo dir = provider.WrapPath(path);
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.NewOutputStream(dir.Resolve("somefile"))));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.NewByteChannel(dir.Resolve("somefile"))));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.NewInputStream(dir.Resolve("somefile"))));
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.NewDirectoryStream(dir)));
    }

    private sealed class AnonymousHandleTrackingFS1 : HandleTrackingFS
    {
        public AnonymousHandleTrackingFS1(string scheme, FileSystem @delegate) : base(scheme, @delegate)
        {
        }

        protected override void OnClose(System.IO.DirectoryInfo path, object stream)
        {
        }

        protected override void OnOpen(System.IO.DirectoryInfo path, object stream)
        {
            throw new System.IO.IOException("boom");
        }
    }
}