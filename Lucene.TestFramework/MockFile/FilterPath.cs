using Lucene.Util;

namespace Lucene.Tests.MockFile;

public class FilterPath : VirtualFileSystemInfo, /*System.IO.FileSystemInfo,*/ IUnwrappable<FileSystemInfo>
{
    /// <summary>
    /// The underlying {@code Path} instance.
    /// </summary>
    internal readonly FileSystemInfo @delegate;
    /// <summary>
    /// The parent {@code FileSystem} for this path.
    /// </summary>
    internal readonly FilterFileSystem fileSystem;
    /// <summary>
    /// Construct a {@code FilterPath} with parent {@code fileSystem}, based on the specified base
    /// path.
    /// </summary>
    /// <param name = "delegate">specified base path.</param>
    /// <param name = "fileSystem">parent fileSystem.</param>
    public FilterPath(FileSystemInfo @delegate, FilterFileSystem fileSystem)
    {
        this.@delegate = @delegate;
        this.fileSystem = fileSystem;
    }

    /// <summary>
    /// Get the underlying wrapped path.
    /// </summary>
    /// <returns>wrapped path.</returns>
    public virtual FileSystemInfo GetDelegate()
    {
        return @delegate;
    }

    public virtual FileSystemInfo Unwrap()
    {
        return @delegate;
    }

    public override FileSystem FileSystem => fileSystem;

    public override bool IsAbsolute => @delegate.IsAbsolute();

    public override FileSystemInfo Root
    {
        get
        {
            FileSystemInfo root = @delegate.GetRoot();
            if (root == null)
            {
                return null;
            }

            return Wrap(root);
        }
    }

    public override FileSystemInfo FileName
    {
        get
        {
            FileSystemInfo fileName = @delegate.GetFileName();
            if (fileName == null)
            {
                return null;
            }

            return Wrap(fileName);
        }
    }

    public override FileSystemInfo Parent
    {
        get
        {
            FileSystemInfo parent = @delegate.GetParent();
            if (parent == null)
            {
                return null;
            }

            return Wrap(parent);
        }
    }

    public override int NameCount => @delegate.GetNameCount();

    public override FileSystemInfo GetName(int index)
    {
        return Wrap(@delegate.GetName(index));
    }

    public override FileSystemInfo Subpath(int beginIndex, int endIndex)
    {
        return Wrap(@delegate.Subpath(beginIndex, endIndex));
    }

    public override bool StartsWith(FileSystemInfo other)
    {
        return @delegate.StartsWith(ToDelegate(other));
    }

    public override bool StartsWith(string other)
    {
        return base.StartsWith(other);
    }

    public override bool EndsWith(FileSystemInfo other)
    {
        return @delegate.EndsWith(ToDelegate(other));
    }

    public override bool EndsWith(string other)
    {
        return base.EndsWith(other);
    }

    public override FileSystemInfo Normalize()
    {
        return Wrap(@delegate.Normalize());
    }

    public override FileSystemInfo Resolve(FileSystemInfo other)
    {
        return Wrap(@delegate.Resolve(ToDelegate(other)));
    }

    public override FileSystemInfo Resolve(string other)
    {
        return base.Resolve(other);
    }

    public override FileSystemInfo ResolveSibling(FileSystemInfo other)
    {
        return Wrap(@delegate.ResolveSibling(ToDelegate(other)));
    }

    public override FileSystemInfo ResolveSibling(string other)
    {
        return base.ResolveSibling(other);
    }

    public override FileSystemInfo Relativize(FileSystemInfo other)
    {
        return Wrap(@delegate.Relativize(ToDelegate(other)));
    }

    public override Uri ToUri()
    {
        return @delegate.ToUri();
    }

    public override string ToString()
    {
        return @delegate.ToString();
    }

    public override FileSystemInfo ToAbsolutePath()
    {
        return Wrap(@delegate.ToAbsolutePath());
    }

    public override FileSystemInfo ToRealPath(params LinkOption[] options)
    {
        return Wrap(@delegate.ToRealPath(options));
    }

    [SuppressForbidden(reason: "Abstract API requires to use java.io.File")]
    public override FileInfo ToFile()
    {
        // TODO: should we throw exception here?
        return @delegate.ToFile();
    }

    public override WatchKey Register(WatchService watcher, Kind<object>[] events, params Modifier[] modifiers)
    {
        return @delegate.Register(watcher, events, modifiers);
    }

    public override WatchKey Register(WatchService watcher, params Kind<object>[] events)
    {
        return @delegate.Register(watcher, events);
    }

    public override IEnumerator<FileSystemInfo> GetEnumerator()
    {
        IEnumerator<FileSystemInfo> iterator = @delegate.GetEnumerator();
        return new AnonymousIEnumerator(this, iterator);
    }

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<FileSystemInfo>, IEnumerator<FileSystemInfo>
    {
        public override bool HasNext()
        {
            return iterator.HasNext();
        }

        public override FileSystemInfo Next()
        {
            return this.pclass.Wrap(iterator.Next());
        }

        //public void Remove()
        //{
        //    iterator.Remove();
        //}

        private readonly IPeekableEnumerator<FileSystemInfo> iterator;
        private readonly FilterPath pclass;
        public AnonymousIEnumerator(FilterPath pclass, IEnumerator<FileSystemInfo> iterator)
        {
            this.pclass = pclass;
            this.iterator = iterator.AsPeekable();
        }
    }

    public override int CompareTo(FileSystemInfo other)
    {
        return @delegate.CompareTo(ToDelegate(other));
    }

    public override int GetHashCode()
    {
        return @delegate is FilterPath ? @delegate.GetHashCode() : @delegate.FullName.HashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        FilterPath other = (FilterPath)obj;
        if (@delegate == null)
        {
            if (other.@delegate != null)
                return false;
        }
        else if (@delegate is FilterPath ? !@delegate.Equals(other.@delegate) : @delegate.FullName != other.@delegate?.FullName)
            return false;
        if (fileSystem == null)
        {
            if (other.fileSystem != null)
                return false;
        }
        else if (!fileSystem.Equals(other.fileSystem))
            return false;
        return true;
    }

    /// <summary>
    /// Unwraps all {@code FilterPath}s, returning the innermost {@code Path}.
    ///
    /// <p>WARNING: this is exposed for testing only!
    /// </summary>
    /// <param name = "path">specified path.</param>
    /// <returns>innermost Path instance</returns>
    public static FileSystemInfo Unwrap(FileSystemInfo path)
    {
        return IUnwrappable<FileSystemInfo>.UnwrapAll(path);
    }

    protected FileSystemInfo Wrap(FileSystemInfo other)
    {
        return fileSystem.parent.WrapPath(other);
    }

    /// <summary>
    /// Override this to customize the unboxing of Path from various operations
    /// </summary>
    protected virtual FileSystemInfo ToDelegate(FileSystemInfo path)
    {
        if (path is FilterPath fp)
        {
            if (fp.fileSystem != fileSystem)
            {
                throw new ProviderMismatchException("mismatch, expected: " + fileSystem.Provider.GetType() + ", got: " + fp.fileSystem.Provider.GetType());
            }

            return fp.@delegate;
        }
        else
        {
            throw new ProviderMismatchException("mismatch, expected: FilterPath, got: " + path.GetType());
        }
    }
}
