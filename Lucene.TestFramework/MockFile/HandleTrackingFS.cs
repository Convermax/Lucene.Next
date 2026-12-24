using Lucene.Util;

namespace Lucene.Tests.MockFile;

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
    protected abstract void OnOpen(FileSystemInfo path, object stream);
    /// <summary>
    /// Called when {@code path} is closed via {@code stream}.
    /// </summary>
    /// <param name = "path">Path that was closed</param>
    /// <param name = "stream">Stream or Channel closed against the path.</param>
    /// <exception cref = "IOException">if an I/O error occurs.</exception>
    protected abstract void OnClose(FileSystemInfo path, object stream);
    /// <summary>
    /// Helper method, to deal with onOpen() throwing exception
    /// </summary>
    internal void CallOpenHook(FileSystemInfo path, IDisposable stream)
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

    public override Stream NewInputStream(FileSystemInfo path, params OpenOption[] options)
    {
        Stream stream = new AnonymousFilterInputStream2(this, base.NewInputStream(path, options), path);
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
            return JavaSystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly Stream @delegate;
        private readonly FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterInputStream2(HandleTrackingFS pclass, Stream @delegate, FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override Stream NewOutputStream(FileSystemInfo path, params OpenOption[] options)
    {
        Stream stream = new AnonymousFilterOutputStream2(this, @delegate.NewOutputStream(ToDelegate(path), options), path);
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
            return JavaSystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly Stream @delegate;
        private readonly FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterOutputStream2(HandleTrackingFS pclass, Stream @delegate, FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override FileChannel NewFileChannel(FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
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
            return JavaSystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly FileChannel @delegate;
        private readonly FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterFileChannel(HandleTrackingFS pclass, FileChannel @delegate, FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override AsynchronousFileChannel NewAsynchronousFileChannel(FileSystemInfo path, HashSet<OpenOption> options, ExecutorService executor, params FileAttribute<object>[] attrs)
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
            return JavaSystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly AsynchronousFileChannel @delegate;
        private readonly FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterAsynchronousFileChannel(HandleTrackingFS pclass, AsynchronousFileChannel @delegate, FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override SeekableByteChannel NewByteChannel(FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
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
            return JavaSystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly SeekableByteChannel @delegate;
        private readonly FileSystemInfo path;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilterSeekableByteChannel(HandleTrackingFS pclass, SeekableByteChannel @delegate, FileSystemInfo path) : base(@delegate)
        {
            this.pclass = pclass;
            this.path = path;
        }
    }

    public override DirectoryStream<FileSystemInfo> NewDirectoryStream(FileSystemInfo dir, Filter<FileSystemInfo> filter)
    {
        Filter<FileSystemInfo> wrappedFilter = new AnonymousFilter(filter, this);
        DirectoryStream<FileSystemInfo> stream = @delegate.NewDirectoryStream(ToDelegate(dir), wrappedFilter);
        stream = new AnonymousFilterDirectoryStream(this, stream, fileSystem, dir);
        CallOpenHook(dir, stream);
        return stream;
    }

    private sealed class AnonymousFilter : Filter<FileSystemInfo>
    {
        public override bool Accept(FileSystemInfo entry)
        {
            return filter.Accept(this.pclass.WrapPath(entry));
        }

        private readonly Filter<FileSystemInfo> filter;
        private readonly HandleTrackingFS pclass;
        public AnonymousFilter(Filter<FileSystemInfo> filter, HandleTrackingFS pclass) : base(filter)
        {
            this.filter = filter;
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
            return JavaSystem.IdentityHashCode(this);
        }

        public override bool Equals(object obj)
        {
            return this == obj;
        }

        private readonly DirectoryStream<FileSystemInfo> stream;
        private readonly FilterFileSystem fileSystem;
        private readonly HandleTrackingFS pclass;
        private readonly FileSystemInfo dir;
        public AnonymousFilterDirectoryStream(HandleTrackingFS pclass, DirectoryStream<FileSystemInfo> stream, FilterFileSystem fileSystem, FileSystemInfo dir) : base(stream, fileSystem)
        {
            this.pclass = pclass;
            this.stream = stream;
            this.fileSystem = fileSystem;
            this.dir = dir;
        }
    }
}
