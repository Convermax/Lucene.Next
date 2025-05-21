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

namespace Lucene.Tests.Mockfile;
public abstract class HandleTrackingFS : FilterFileSystemProvider
{
    /// <summary>
    /// Create a new instance, identified by {@code scheme} and passing through operations to {@code
    /// delegate}.
    /// </summary>
    /// <param name = "scheme">URI scheme for this provider</param>
    /// <param name = "delegate">delegate filesystem to wrap.</param>
    public HandleTrackingFS(string scheme, FileSystem @delegate) : base(scheme, @delegate)
    {
    }

    /// <summary>
    /// Called when {@code path} is opened via {@code stream}.
    /// </summary>
    /// <param name = "path">Path that was opened</param>
    /// <param name = "stream">Stream or Channel opened against the path.</param>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    protected abstract void OnOpen(System.IO.FileSystemInfo path, object stream);
    /// <summary>
    /// Called when {@code path} is closed via {@code stream}.
    /// </summary>
    /// <param name = "path">Path that was closed</param>
    /// <param name = "stream">Stream or Channel closed against the path.</param>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    protected abstract void OnClose(System.IO.FileSystemInfo path, object stream);
    /// <summary>
    /// Helper method, to deal with onOpen() throwing exception
    /// </summary>
    internal void CallOpenHook(System.IO.FileSystemInfo path, IDisposable stream)
    {
        bool success = false;
        try
        {
            OnOpen(path, stream);
            success = true;
        }
        finally
        {
            if (!success)
            {
                IOUtils.CloseWhileHandlingException(stream);
            }
        }
    }

    public override System.IO.Stream NewInputStream(System.IO.FileSystemInfo path, params OpenOption[] options)
    {
        System.IO.Stream stream = new AnonymousFilterInputStream2(this, base.NewInputStream(path, options), path);
        CallOpenHook(path, stream);
        return stream;
    }

    private sealed class AnonymousFilterInputStream2 : FilterInputStream2
    {
        internal bool closed;
        public override void Dispose()
        {
            try
            {
                if (!closed)
                {
                    closed = true;
                    this.pclass.OnClose(path, this);
                }
            }
            finally
            {
                base.Dispose();
            }
        }

        public override string ToString()
        {
            return "InputStream(" + path.ToString() + ")";
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly System.IO.Stream @delegate;
        private readonly System.IO.FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterInputStream2(HandleTrackingFS pclass, System.IO.Stream @delegate, System.IO.FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override System.IO.Stream NewOutputStream(System.IO.FileSystemInfo path, params OpenOption[] options)
    {
        System.IO.Stream stream = new AnonymousFilterOutputStream2(this, @delegate.NewOutputStream(ToDelegate(path), options), path);
        CallOpenHook(path, stream);
        return stream;
    }

    private sealed class AnonymousFilterOutputStream2 : FilterOutputStream2
    {
        internal bool closed;
        public override void Dispose()
        {
            try
            {
                if (!closed)
                {
                    closed = true;
                    this.pclass.OnClose(path, this);
                }
            }
            finally
            {
                base.Dispose();
            }
        }

        public override string ToString()
        {
            return "OutputStream(" + path.ToString() + ")";
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        public override bool CanRead
        {
            get
            {
                throw new NotImplementedException();
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public override long Position
        {
            set
            {
                throw new NotImplementedException();
            }
        }

        public override long Seek(long offset, System.IO.SeekOrigin origin)
        {
            throw new NotImplementedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotImplementedException();
        }

        public override bool CanWrite
        {
            get
            {
                return false;
            }
        }

        public override bool CanSeek
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override long Length
        {
            set
            {
                throw new NotImplementedException();
            }
        }

        public override long Seek(long offset, System.IO.SeekOrigin origin)
        {
            throw new NotImplementedException();
        }

        public override void SetLength(long value)
        {
            throw new NotImplementedException();
        }

        private readonly System.IO.Stream @delegate;
        private readonly System.IO.FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterOutputStream2(HandleTrackingFS pclass, System.IO.Stream @delegate, System.IO.FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override FileChannel NewFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        FileChannel channel = new AnonymousFilterFileChannel(this, @delegate.NewFileChannel(ToDelegate(path), options, attrs), path);
        CallOpenHook(path, channel);
        return channel;
    }

    private sealed class AnonymousFilterFileChannel : FilterFileChannel
    {
        internal bool closed;
        protected override void ImplCloseChannel()
        {
            if (!closed)
            {
                closed = true;
                try
                {
                    this.pclass.OnClose(path, this);
                }
                finally
                {
                    base.ImplCloseChannel();
                }
            }
        }

        public override string ToString()
        {
            return "FileChannel(" + path.ToString() + ")";
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly System.FileChannel @delegate;
        private readonly System.IO.FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterFileChannel(HandleTrackingFS pclass, System.FileChannel @delegate, System.IO.FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override AsynchronousFileChannel NewAsynchronousFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, ExecutorService executor, params FileAttribute<object>[] attrs)
    {
        AsynchronousFileChannel channel = new AnonymousFilterAsynchronousFileChannel(this, base.NewAsynchronousFileChannel(path, options, executor, attrs), path);
        CallOpenHook(path, channel);
        return channel;
    }

    private sealed class AnonymousFilterAsynchronousFileChannel : FilterAsynchronousFileChannel
    {
        internal bool closed;
        public override void Dispose()
        {
            try
            {
                if (!closed)
                {
                    closed = true;
                    this.pclass.OnClose(path, this);
                }
            }
            finally
            {
                base.Dispose();
            }
        }

        public override string ToString()
        {
            return "AsynchronousFileChannel(" + path.ToString() + ")";
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly System.AsynchronousFileChannel @delegate;
        private readonly System.IO.FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterAsynchronousFileChannel(HandleTrackingFS pclass, System.AsynchronousFileChannel @delegate, System.IO.FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override SeekableByteChannel NewByteChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        SeekableByteChannel channel = new AnonymousFilterSeekableByteChannel(this, base.NewByteChannel(path, options, attrs), path);
        CallOpenHook(path, channel);
        return channel;
    }

    private sealed class AnonymousFilterSeekableByteChannel : FilterSeekableByteChannel
    {
        internal bool closed;
        public override void Dispose()
        {
            try
            {
                if (!closed)
                {
                    closed = true;
                    this.pclass.OnClose(path, this);
                }
            }
            finally
            {
                base.Dispose();
            }
        }

        public override string ToString()
        {
            return "SeekableByteChannel(" + path.ToString() + ")";
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly System.SeekableByteChannel @delegate;
        private readonly System.IO.FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterSeekableByteChannel(HandleTrackingFS pclass, System.SeekableByteChannel @delegate, System.IO.FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override DirectoryStream<System.IO.FileSystemInfo> NewDirectoryStream(System.IO.FileSystemInfo dir, Filter<System.IO.FileSystemInfo> filter)
    {
        Filter<System.IO.FileSystemInfo> wrappedFilter = new AnonymousFilter(filter, this);
        DirectoryStream<System.IO.FileSystemInfo> stream = @delegate.NewDirectoryStream(ToDelegate(dir), wrappedFilter);
        stream = new AnonymousFilterDirectoryStream(this, stream, fileSystem, dir);
        CallOpenHook(dir, stream);
        return stream;
    }

    private sealed class AnonymousFilter : Filter
    {
        public bool Accept(System.IO.FileSystemInfo entry)
        {
            return filter.Accept(this.pclass.WrapPath(entry));
        }

        private readonly Filter<System.IO.FileSystemInfo> filter;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilter(Filter<System.IO.FileSystemInfo> filter, HandleTrackingFS pclass) : base(filter)
        {
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousFilterDirectoryStream : FilterDirectoryStream
    {
        internal bool closed;
        public override void Dispose()
        {
            try
            {
                if (!closed)
                {
                    closed = true;
                    this.pclass.OnClose(dir, this);
                }
            }
            finally
            {
                base.Dispose();
            }
        }

        public override string ToString()
        {
            return "DirectoryStream(" + dir + ")";
        }

        public override int GetHashCode()
        {
            return DummySystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly System.DirectoryStream<System.IO.FileSystemInfo> stream;
        private readonly Lucene.Tests.Mockfile.FilterFileSystem fileSystem;
        private readonly HandleTrackingFS pclass;
        private readonly System.IO.FileSystemInfo dir;
        public AnonymousFilterDirectoryStream(HandleTrackingFS pclass, System.DirectoryStream<System.IO.FileSystemInfo> stream, Lucene.Tests.Mockfile.FilterFileSystem fileSystem, System.IO.FileSystemInfo dir) : base(stream, fileSystem)
        {
            this.pclass = pclass;
            this.stream = stream;
            this.fileSystem = fileSystem;
            this.dir = dir;
        }
    }
}