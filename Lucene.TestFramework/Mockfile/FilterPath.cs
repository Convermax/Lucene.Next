using Lucene.Tests.Util;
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
public class FilterPath : DummyFileSystemInfo, /*System.IO.FileSystemInfo,*/ Unwrappable<System.IO.FileSystemInfo>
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
    public FilterPath(System.IO.FileSystemInfo @delegate, FilterFileSystem fileSystem)
    {
        this.@delegate = @delegate;
        this.fileSystem = fileSystem;
    }

    /// <summary>
    /// Get the underlying wrapped path.
    /// </summary>
    /// <returns>wrapped path.</returns>
    public virtual System.IO.FileSystemInfo GetDelegate()
    {
        return @delegate;
    }

    public virtual System.IO.FileSystemInfo Unwrap()
    {
        return @delegate;
    }

    public override FileSystem GetFileSystem()
    {
        return fileSystem;
    }

    public override bool IsAbsolute()
    {
        return @delegate.IsAbsolute();
    }

    public override System.IO.FileSystemInfo GetRoot()
    {
        System.IO.FileSystemInfo root = @delegate.GetRoot();
        if (root == null)
        {
            return null;
        }

        return Wrap(root);
    }

    public override System.IO.FileSystemInfo GetFileName()
    {
        System.IO.FileSystemInfo fileName = @delegate.GetFileName();
        if (fileName == null)
        {
            return null;
        }

        return Wrap(fileName);
    }

    public override System.IO.FileSystemInfo GetParent()
    {
        System.IO.FileSystemInfo parent = @delegate.GetParent();
        if (parent == null)
        {
            return null;
        }

        return Wrap(parent);
    }

    public override int GetNameCount()
    {
        return @delegate.GetNameCount();
    }

    public override System.IO.FileSystemInfo GetName(int index)
    {
        return Wrap(@delegate.GetName(index));
    }

    public override System.IO.FileSystemInfo Subpath(int beginIndex, int endIndex)
    {
        return Wrap(@delegate.Subpath(beginIndex, endIndex));
    }

    public override bool StartsWith(System.IO.FileSystemInfo other)
    {
        return @delegate.StartsWith(ToDelegate(other));
    }

    public override bool StartsWith(string other)
    {
        return base.StartsWith(other);
    }

    public override bool EndsWith(System.IO.FileSystemInfo other)
    {
        return @delegate.EndsWith(ToDelegate(other));
    }

    public override bool EndsWith(string other)
    {
        return base.EndsWith(other);
    }

    public override System.IO.FileSystemInfo Normalize()
    {
        return Wrap(@delegate.Normalize());
    }

    public override System.IO.FileSystemInfo Resolve(System.IO.FileSystemInfo other)
    {
        return Wrap(@delegate.Resolve(ToDelegate(other)));
    }

    public override System.IO.FileSystemInfo Resolve(string other)
    {
        return base.Resolve(other);
    }

    public override System.IO.FileSystemInfo ResolveSibling(System.IO.FileSystemInfo other)
    {
        return Wrap(@delegate.ResolveSibling(ToDelegate(other)));
    }

    public override System.IO.FileSystemInfo ResolveSibling(string other)
    {
        return base.ResolveSibling(other);
    }

    public override System.IO.FileSystemInfo Relativize(System.IO.FileSystemInfo other)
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

    public override System.IO.FileSystemInfo ToAbsolutePath()
    {
        return Wrap(@delegate.ToAbsolutePath());
    }

    public override System.IO.FileSystemInfo ToRealPath(params LinkOption[] options)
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

    public override IEnumerator<System.IO.FileSystemInfo> GetEnumerator()
    {
        IEnumerator<System.IO.FileSystemInfo> iterator = @delegate.GetEnumerator();
        return new AnonymousIEnumerator(this, iterator);
    }

    private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<System.IO.FileSystemInfo>, IEnumerator<System.IO.FileSystemInfo>
    {
        public override bool HasNext()
        {
            return iterator.HasNext();
        }

        public override System.IO.FileSystemInfo Next()
        {
            return this.pclass.Wrap(iterator.Next());
        }

        //public void Remove()
        //{
        //    iterator.Remove();
        //}

        private readonly IPeekableEnumerator<System.IO.FileSystemInfo> iterator;
        private readonly FilterPath pclass;
        public AnonymousIEnumerator(FilterPath pclass, IEnumerator<System.IO.FileSystemInfo> iterator)
        {
            this.pclass = pclass;
            this.iterator = iterator.AsPeekable();
        }
    }

    public override int CompareTo(System.IO.FileSystemInfo other)
    {
        return @delegate.CompareTo(ToDelegate(other));
    }

    public override int GetHashCode()
    {
        return @delegate is FilterPath ? @delegate.GetHashCode() : TestUtil.StableHashCode(@delegate.FullName);
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        FilterPath other = (FilterPath)(obj);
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
    public static System.IO.FileSystemInfo Unwrap(System.IO.FileSystemInfo path)
    {
        return Unwrappable<FileSystemInfo>.UnwrapAll(path);
    }

    protected System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo other)
    {
        return fileSystem.parent.WrapPath(other);
    }

    /// <summary>
    /// Override this to customize the unboxing of Path from various operations
    /// </summary>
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
}