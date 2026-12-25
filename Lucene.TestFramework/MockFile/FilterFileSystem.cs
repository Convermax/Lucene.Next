namespace Lucene.Tests.MockFile;

public class FilterFileSystem : FileSystem
{
    /// <summary>
    /// FileSystemProvider that created this FilterFileSystem
    /// </summary>
    internal readonly FilterFileSystemProvider parent;
    /// <summary>
    /// The underlying {@code FileSystem} instance.
    /// </summary>
    protected readonly FileSystem @delegate;
    /// <summary>
    /// Construct a {@code FilterFileSystem} based on the specified base filesystem.
    ///
    /// <p>Note that base filesystem is closed if this filesystem is closed, however the default
    /// filesystem provider will never be closed, it doesn't support that.
    /// </summary>
    /// <param name = "delegate">specified base channel.</param>
    public FilterFileSystem(FilterFileSystemProvider parent, FileSystem @delegate)
    {
        this.parent = Objects.RequireNonNull(parent);
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    public override FilterFileSystemProvider Provider => parent;

    public override void Dispose()
    {
        if (@delegate == FileSystems.Default)
        {
            // you can't close the default provider!
            parent.OnClose();
        }
        else
        {
            using (FileSystem d = @delegate)
            {
                // avoid stupid compiler warning
                if (Asserts.Enabled && !(d != null))
                    throw new InvalidOperationException("d!=null");
                parent.OnClose();
            }
        }
    }

    public override bool IsOpen => @delegate.IsOpen;

    public override bool IsReadOnly => @delegate.IsReadOnly;

    public override string Separator => @delegate.Separator;

    public override IEnumerable<FileSystemInfo> RootDirectories
    {
        get
        {
            IEnumerable<FileSystemInfo> roots = @delegate.RootDirectories;
            return WrapperUtils.Create(() =>
            {
                IEnumerator<FileSystemInfo> iterator = roots.GetEnumerator();
                return new AnonymousIEnumerator(this, iterator);
            });
        }
    }

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<FileSystemInfo>, IEnumerator<FileSystemInfo>
    {
        public override bool HasNext()
        {
            return iterator.HasNext();
        }

        public override FileSystemInfo Next()
        {
            return this.pclass.parent.WrapPath(iterator.Next());
        }

        //public void Remove()
        //{
        //    iterator.Remove();
        //}

        private readonly FilterFileSystem pclass;
        private readonly IPeekableEnumerator<FileSystemInfo> iterator;
        public AnonymousIEnumerator(FilterFileSystem pclass, IEnumerator<FileSystemInfo> iterator)
        {
            this.pclass = pclass;
            this.iterator = iterator.AsPeekable();
        }
    }

    public override IEnumerable<FileStore> FileStores
    {
        get
        {
            IEnumerable<FileStore> fileStores = @delegate.FileStores;
            return WrapperUtils.Create(() =>
            {
                IEnumerator<FileStore> iterator = fileStores.GetEnumerator();
                return new AnonymousIEnumerator1(this, iterator);
            });
        }
    }

    private sealed class AnonymousIEnumerator1 : JavaIteratorAdapter<FileStore>, IEnumerator<FileStore>
    {
        public override bool HasNext()
        {
            return iterator.HasNext();
        }

        public override FileStore Next()
        {
            return new FilterFileStore(iterator.Next(), this.pclass.parent.GetScheme());
        }

        //public void Remove()
        //{
        //    iterator.Remove();
        //}

        private readonly FilterFileSystem pclass;
        private readonly IPeekableEnumerator<FileStore> iterator;
        public AnonymousIEnumerator1(FilterFileSystem pclass, IEnumerator<FileStore> iterator)
        {
            this.pclass = pclass;
            this.iterator = iterator.AsPeekable();
        }
    }

    public override HashSet<string> SupportedFileAttributeViews => @delegate.SupportedFileAttributeViews;

    public override FileSystemInfo GetPath(string first, params string[] more)
    {
        return parent.WrapPath(@delegate.GetPath(first, more));
    }

    public override PathMatcher GetPathMatcher(string syntaxAndPattern)
    {
        PathMatcher matcher = @delegate.GetPathMatcher(syntaxAndPattern);
        return (path) =>
        {
            if (path is FilterPath)
            {
                return matcher(((FilterPath)path).@delegate);
            }

            return false;
        };
    }

    public override UserPrincipalLookupService UserPrincipalLookupService => @delegate.UserPrincipalLookupService;

    public override WatchService NewWatchService()
    {
        return @delegate.NewWatchService();
    }

    /// <summary>
    /// Returns the {@code FileSystem} we wrap.
    /// </summary>
    public virtual FileSystem GetDelegate()
    {
        return @delegate;
    }
}
