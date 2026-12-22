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

    public virtual FileSystem NewFileSystem(System.IO.FileSystemInfo path, Dictionary<string, object> env)
    {
        if (fileSystem == null)
        {
            throw new InvalidOperationException("subclass did not initialize singleton filesystem");
        }

        return fileSystem;
    }

    public override FileSystem GetFileSystem(Uri uri)
    {
        if (fileSystem == null)
        {
            throw new InvalidOperationException("subclass did not initialize singleton filesystem");
        }

        return fileSystem;
    }

    public override System.IO.FileSystemInfo GetPath(Uri uri)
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
    public virtual FilterPath WrapPath(System.IO.FileSystemInfo path)
    {
        return new FilterPath(path, fileSystem);
    }

    public override void CreateDirectory(System.IO.FileSystemInfo dir, params FileAttribute<object>[] attrs)
    {
        @delegate.CreateDirectory(ToDelegate(dir), attrs);
    }

    public override void Delete(System.IO.FileSystemInfo path)
    {
        @delegate.Delete(ToDelegate(path));
    }

    public override void Copy(System.IO.FileSystemInfo source, System.IO.FileSystemInfo target, params CopyOption[] options)
    {
        @delegate.Copy(ToDelegate(source), ToDelegate(target), options);
    }

    public override void Move(System.IO.FileSystemInfo source, System.IO.FileSystemInfo target, params CopyOption[] options)
    {
        @delegate.Move(ToDelegate(source), ToDelegate(target), options);
    }

    public override bool IsSameFile(System.IO.FileSystemInfo path, System.IO.FileSystemInfo path2)
    {
        return @delegate.IsSameFile(ToDelegate(path), ToDelegate(path2));
    }

    public override bool IsHidden(System.IO.FileSystemInfo path)
    {
        return @delegate.IsHidden(ToDelegate(path));
    }

    public override FileStore GetFileStore(System.IO.FileSystemInfo path)
    {
        return @delegate.GetFileStore(ToDelegate(path));
    }

    public override void CheckAccess(System.IO.FileSystemInfo path, params AccessMode[] modes)
    {
        @delegate.CheckAccess(ToDelegate(path), modes);
    }

    public override V GetFileAttributeView<V>(System.IO.FileSystemInfo path, Type type, params LinkOption[] options)
    {
        return @delegate.GetFileAttributeView<V>(ToDelegate(path), type, options);
    }

    public override A ReadAttributes<A>(System.IO.FileSystemInfo path, Type type, params LinkOption[] options)
    {
        return @delegate.ReadAttributes<A>(ToDelegate(path), type, options);
    }

    public override Dictionary<string, object> ReadAttributes(System.IO.FileSystemInfo path, string attributes, params LinkOption[] options)
    {
        return @delegate.ReadAttributes(ToDelegate(path), attributes, options);
    }

    public override void SetAttribute(System.IO.FileSystemInfo path, string attribute, object value, params LinkOption[] options)
    {
        @delegate.SetAttribute(ToDelegate(path), attribute, value, options);
    }

    public override System.IO.Stream NewInputStream(System.IO.FileSystemInfo path, params OpenOption[] options)
    {
        return @delegate.NewInputStream(ToDelegate(path), options);
    }

    public override System.IO.Stream NewOutputStream(System.IO.FileSystemInfo path, params OpenOption[] options)
    {
        return @delegate.NewOutputStream(ToDelegate(path), options);
    }

    public override FileChannel NewFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        return @delegate.NewFileChannel(ToDelegate(path), options, attrs);
    }

    public override AsynchronousFileChannel NewAsynchronousFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, ExecutorService executor, params FileAttribute<object>[] attrs)
    {
        return @delegate.NewAsynchronousFileChannel(ToDelegate(path), options, executor, attrs);
    }

    public override SeekableByteChannel NewByteChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        return @delegate.NewByteChannel(ToDelegate(path), options, attrs);
    }

    public override DirectoryStream<System.IO.FileSystemInfo> NewDirectoryStream(System.IO.FileSystemInfo dir, Filter<System.IO.FileSystemInfo> filter)
    {
        Filter<System.IO.FileSystemInfo> wrappedFilter = new AnonymousFilter(this, filter);
        return new FilterDirectoryStream(@delegate.NewDirectoryStream(ToDelegate(dir), wrappedFilter), fileSystem);
    }

    private sealed class AnonymousFilter : Filter<System.IO.FileSystemInfo>
    {
        public override bool Accept(System.IO.FileSystemInfo entry)
        {
            return filter.Accept(this.pclass.WrapPath(entry));
        }

        private readonly FilterFileSystemProvider pclass;
        private readonly Filter<System.IO.FileSystemInfo> filter;
        public AnonymousFilter(FilterFileSystemProvider pclass, Filter<System.IO.FileSystemInfo> filter)
        {
            this.pclass = pclass;
            this.filter = filter;
        }
    }

    public override void CreateSymbolicLink(System.IO.FileSystemInfo link, System.IO.FileSystemInfo target, params FileAttribute<object>[] attrs)
    {
        @delegate.CreateSymbolicLink(ToDelegate(link), ToDelegate(target), attrs);
    }

    public override void CreateLink(System.IO.FileSystemInfo link, System.IO.FileSystemInfo existing)
    {
        @delegate.CreateLink(ToDelegate(link), ToDelegate(existing));
    }

    public override bool DeleteIfExists(System.IO.FileSystemInfo path)
    {
        return @delegate.DeleteIfExists(ToDelegate(path));
    }

    public override System.IO.FileSystemInfo ReadSymbolicLink(System.IO.FileSystemInfo link)
    {
        return @delegate.ReadSymbolicLink(ToDelegate(link));
    }

    protected virtual System.IO.FileSystemInfo ToDelegate(System.IO.FileSystemInfo path)
    {
        if (path is FilterPath fp)
        {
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
    internal virtual void OnClose()
    {
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @delegate + ")";
    }

}