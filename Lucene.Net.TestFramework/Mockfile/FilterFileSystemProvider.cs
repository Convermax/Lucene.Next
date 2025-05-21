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

namespace Org.Apache.Lucene.Tests.Mockfile;
public abstract class FilterFileSystemProvider : FileSystemProvider
{
    /// <summary>
    /// The underlying {@code FileSystemProvider}.
    /// </summary>
    protected readonly FileSystemProvider @delegate;
    /// <summary>
    /// The underlying {@code FileSystem} instance.
    /// </summary>
    protected FilterFileSystem fileSystem;
    /// <summary>
    /// The URI scheme for this provider.
    /// </summary>
    protected readonly string scheme;
    /// <summary>
    /// Construct a {@code FilterFileSystemProvider} indicated by the specified {@code scheme} and
    /// wrapping functionality of the provider of the specified base filesystem.
    /// </summary>
    /// <param name = "scheme">URI scheme</param>
    /// <param name = "delegateInstance">specified base filesystem.</param>
    public FilterFileSystemProvider(string scheme, FileSystem delegateInstance)
    {
        this.scheme = Objects.RequireNonNull(scheme);
        Objects.RequireNonNull(delegateInstance);
        this.@delegate = delegateInstance.Provider();
        this.fileSystem = new FilterFileSystem(this, delegateInstance);
    }

    /// <summary>
    /// Construct a {@code FilterFileSystemProvider} indicated by the specified {@code scheme} and
    /// wrapping functionality of the provider. You must set the singleton {@code filesystem} yourself.
    /// </summary>
    /// <param name = "scheme">URI scheme</param>
    /// <param name = "delegate">specified base provider.</param>
    public FilterFileSystemProvider(string scheme, FileSystemProvider @delegate)
    {
        this.scheme = Objects.RequireNonNull(scheme);
        this.@delegate = Objects.RequireNonNull(@delegate);
    }

    public virtual string GetScheme()
    {
        return scheme;
    }

    public virtual FileSystem NewFileSystem(Uri uri, Dictionary<string, object> env)
    {
        if (fileSystem == null)
        {
            throw new InvalidOperationException("subclass did not initialize singleton filesystem");
        }

        return fileSystem;
    }

    public virtual FileSystem NewFileSystem(System.IO.DirectoryInfo path, Dictionary<string, object> env)
    {
        if (fileSystem == null)
        {
            throw new InvalidOperationException("subclass did not initialize singleton filesystem");
        }

        return fileSystem;
    }

    public virtual FileSystem GetFileSystem(Uri uri)
    {
        if (fileSystem == null)
        {
            throw new InvalidOperationException("subclass did not initialize singleton filesystem");
        }

        return fileSystem;
    }

    public virtual System.IO.DirectoryInfo GetPath(Uri uri)
    {
        if (fileSystem == null)
        {
            throw new InvalidOperationException("subclass did not initialize singleton filesystem");
        }

        return WrapPath(@delegate.GetPath(uri));
    }

    /// <summary>
    /// wraps a Path with provider-specific behavior
    /// </summary>
    public virtual FilterPath WrapPath(System.IO.DirectoryInfo path)
    {
        return new FilterPath(path, fileSystem);
    }

    public virtual void CreateDirectory(System.IO.DirectoryInfo dir, params FileAttribute<object>[] attrs)
    {
        @delegate.CreateDirectory(ToDelegate(dir), attrs);
    }

    public virtual void Delete(System.IO.DirectoryInfo path)
    {
        @delegate.Delete(ToDelegate(path));
    }

    public virtual void Copy(System.IO.DirectoryInfo source, System.IO.DirectoryInfo target, params CopyOption[] options)
    {
        @delegate.Copy(ToDelegate(source), ToDelegate(target), options);
    }

    public virtual void Move(System.IO.DirectoryInfo source, System.IO.DirectoryInfo target, params CopyOption[] options)
    {
        @delegate.Move(ToDelegate(source), ToDelegate(target), options);
    }

    public virtual bool IsSameFile(System.IO.DirectoryInfo path, System.IO.DirectoryInfo path2)
    {
        return @delegate.IsSameFile(ToDelegate(path), ToDelegate(path2));
    }

    public virtual bool IsHidden(System.IO.DirectoryInfo path)
    {
        return @delegate.IsHidden(ToDelegate(path));
    }

    public virtual FileStore GetFileStore(System.IO.DirectoryInfo path)
    {
        return @delegate.GetFileStore(ToDelegate(path));
    }

    public virtual void CheckAccess(System.IO.DirectoryInfo path, params AccessMode[] modes)
    {
        @delegate.CheckAccess(ToDelegate(path), modes);
    }

    public virtual V GetFileAttributeView<V>(System.IO.DirectoryInfo path, Type type, params LinkOption[] options)
        where V : FileAttributeView
    {
        return @delegate.GetFileAttributeView(ToDelegate(path), type, options);
    }

    public virtual A ReadAttributes<A>(System.IO.DirectoryInfo path, Type type, params LinkOption[] options)
        where A : BasicFileAttributes
    {
        return @delegate.ReadAttributes(ToDelegate(path), type, options);
    }

    public virtual Dictionary<string, object> ReadAttributes(System.IO.DirectoryInfo path, string attributes, params LinkOption[] options)
    {
        return @delegate.ReadAttributes(ToDelegate(path), attributes, options);
    }

    public virtual void SetAttribute(System.IO.DirectoryInfo path, string attribute, object value, params LinkOption[] options)
    {
        @delegate.SetAttribute(ToDelegate(path), attribute, value, options);
    }

    public virtual System.IO.Stream NewInputStream(System.IO.DirectoryInfo path, params OpenOption[] options)
    {
        return @delegate.NewInputStream(ToDelegate(path), options);
    }

    public virtual System.IO.Stream NewOutputStream(System.IO.DirectoryInfo path, params OpenOption[] options)
    {
        return @delegate.NewOutputStream(ToDelegate(path), options);
    }

    public virtual FileChannel NewFileChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        return @delegate.NewFileChannel(ToDelegate(path), options, attrs);
    }

    public virtual AsynchronousFileChannel NewAsynchronousFileChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, ExecutorService executor, params FileAttribute<object>[] attrs)
    {
        return @delegate.NewAsynchronousFileChannel(ToDelegate(path), options, executor, attrs);
    }

    public virtual SeekableByteChannel NewByteChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        return @delegate.NewByteChannel(ToDelegate(path), options, attrs);
    }

    public virtual DirectoryStream<System.IO.DirectoryInfo> NewDirectoryStream(System.IO.DirectoryInfo dir, Filter<System.IO.DirectoryInfo> filter)
    {
        Filter<System.IO.DirectoryInfo> wrappedFilter = new AnonymousFilter(this, filter);
        return new FilterDirectoryStream(@delegate.NewDirectoryStream(ToDelegate(dir), wrappedFilter), fileSystem);
    }

    private sealed class AnonymousFilter : Filter<System.IO.DirectoryInfo>
    {
        public bool Accept(System.IO.DirectoryInfo entry)
        {
            return filter.Accept(this.pclass.WrapPath(entry));
        }

        private readonly FilterFileSystemProvider pclass;
        private readonly Filter<System.IO.DirectoryInfo> filter;
        public AnonymousFilter(FilterFileSystemProvider pclass, Filter<System.IO.DirectoryInfo> filter)
        {
            this.pclass = pclass;
            this.filter = filter;
        }
    }

    public virtual void CreateSymbolicLink(System.IO.DirectoryInfo link, System.IO.DirectoryInfo target, params FileAttribute<object>[] attrs)
    {
        @delegate.CreateSymbolicLink(ToDelegate(link), ToDelegate(target), attrs);
    }

    public virtual void CreateLink(System.IO.DirectoryInfo link, System.IO.DirectoryInfo existing)
    {
        @delegate.CreateLink(ToDelegate(link), ToDelegate(existing));
    }

    public virtual bool DeleteIfExists(System.IO.DirectoryInfo path)
    {
        return @delegate.DeleteIfExists(ToDelegate(path));
    }

    public virtual System.IO.DirectoryInfo ReadSymbolicLink(System.IO.DirectoryInfo link)
    {
        return @delegate.ReadSymbolicLink(ToDelegate(link));
    }

    protected virtual System.IO.DirectoryInfo ToDelegate(System.IO.DirectoryInfo path)
    {
        if (path is FilterPath)
        {
            FilterPath fp = (FilterPath)(path);
            if (fp.fileSystem != fileSystem)
            {
                throw new ProviderMismatchException("mismatch, expected: " + fileSystem.Provider().GetType() + ", got: " + fp.fileSystem.Provider().GetType());
            }

            return fp.@delegate;
        }
        else
        {
            throw new ProviderMismatchException("mismatch, expected: FilterPath, got: " + path.GetType());
        }
    }

    /// <summary>
    /// Override to trigger some behavior when the filesystem is closed.
    /// 
    /// <p>This is always called for each FilterFileSystemProvider in the chain.
    /// </summary>
    protected virtual void OnClose()
    {
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @delegate + ")";
    }
}