using Org.Apache.Lucene.Util;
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
public class FilterPath : System.IO.DirectoryInfo, Unwrappable<System.IO.DirectoryInfo>
{
    /// <summary>
    /// The underlying {@code Path} instance.
    /// </summary>
    protected readonly System.IO.DirectoryInfo @delegate;
    /// <summary>
    /// The parent {@code FileSystem} for this path.
    /// </summary>
    protected readonly FilterFileSystem fileSystem;
    /// <summary>
    /// Construct a {@code FilterPath} with parent {@code fileSystem}, based on the specified base
    /// path.
    /// </summary>
    /// <param name = "delegate">specified base path.</param>
    /// <param name = "fileSystem">parent fileSystem.</param>
    public FilterPath(System.IO.DirectoryInfo @delegate, FilterFileSystem fileSystem)
    {
        this.@delegate = @delegate;
        this.fileSystem = fileSystem;
    }

    /// <summary>
    /// Get the underlying wrapped path.
    /// </summary>
    /// <returns>wrapped path.</returns>
    public virtual System.IO.DirectoryInfo GetDelegate()
    {
        return @delegate;
    }

    public virtual System.IO.DirectoryInfo Unwrap()
    {
        return @delegate;
    }

    public virtual FileSystem GetFileSystem()
    {
        return fileSystem;
    }

    public virtual bool IsAbsolute()
    {
        return @delegate.IsAbsolute();
    }

    public virtual System.IO.DirectoryInfo GetRoot()
    {
        System.IO.DirectoryInfo root = @delegate.GetRoot();
        if (root == null)
        {
            return null;
        }

        return Wrap(root);
    }

    public virtual System.IO.DirectoryInfo GetFileName()
    {
        System.IO.DirectoryInfo fileName = @delegate.GetFileName();
        if (fileName == null)
        {
            return null;
        }

        return Wrap(fileName);
    }

    public virtual System.IO.DirectoryInfo GetParent()
    {
        System.IO.DirectoryInfo parent = @delegate.GetParent();
        if (parent == null)
        {
            return null;
        }

        return Wrap(parent);
    }

    public virtual int GetNameCount()
    {
        return @delegate.GetNameCount();
    }

    public virtual System.IO.DirectoryInfo GetName(int index)
    {
        return Wrap(@delegate.GetName(index));
    }

    public virtual System.IO.DirectoryInfo Subpath(int beginIndex, int endIndex)
    {
        return Wrap(@delegate.Subpath(beginIndex, endIndex));
    }

    public virtual bool StartsWith(System.IO.DirectoryInfo other)
    {
        return @delegate.StartsWith(ToDelegate(other));
    }

    public bool StartsWith(string other)
    {
        return base.StartsWith(other);
    }

    public virtual bool EndsWith(System.IO.DirectoryInfo other)
    {
        return @delegate.EndsWith(ToDelegate(other));
    }

    public bool EndsWith(string other)
    {
        return base.EndsWith(other);
    }

    public virtual System.IO.DirectoryInfo Normalize()
    {
        return Wrap(@delegate.Normalize());
    }

    public virtual System.IO.DirectoryInfo Resolve(System.IO.DirectoryInfo other)
    {
        return Wrap(@delegate.Resolve(ToDelegate(other)));
    }

    public System.IO.DirectoryInfo Resolve(string other)
    {
        return base.Resolve(other);
    }

    public virtual System.IO.DirectoryInfo ResolveSibling(System.IO.DirectoryInfo other)
    {
        return Wrap(@delegate.ResolveSibling(ToDelegate(other)));
    }

    public System.IO.DirectoryInfo ResolveSibling(string other)
    {
        return base.ResolveSibling(other);
    }

    public virtual System.IO.DirectoryInfo Relativize(System.IO.DirectoryInfo other)
    {
        return Wrap(@delegate.Relativize(ToDelegate(other)));
    }

    public virtual Uri ToUri()
    {
        return @delegate.ToUri();
    }

    public override string ToString()
    {
        return @delegate.ToString();
    }

    public virtual System.IO.DirectoryInfo ToAbsolutePath()
    {
        return Wrap(@delegate.ToAbsolutePath());
    }

    public virtual System.IO.DirectoryInfo ToRealPath(params LinkOption[] options)
    {
        return Wrap(@delegate.ToRealPath(options));
    }

    [SuppressForbidden(reason: "Abstract API requires to use java.io.File")]
    public virtual File ToFile()
    {
        // TODO: should we throw exception here?
        return @delegate.ToFile();
    }

    public virtual WatchKey Register(WatchService watcher, Kind<object>[] events, params Modifier[] modifiers)
    {
        return @delegate.Register(watcher, events, modifiers);
    }

    public virtual WatchKey Register(WatchService watcher, params Kind<object>[] events)
    {
        return @delegate.Register(watcher, events);
    }

    public virtual IEnumerator<System.IO.DirectoryInfo> GetEnumerator()
    {
        IEnumerator<System.IO.DirectoryInfo> iterator = @delegate.GetEnumerator();
        return new AnonymousIEnumerator(iterator);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<System.IO.DirectoryInfo>
    {
        public bool HasNext()
        {
            return iterator.HasNext();
        }

        public System.IO.DirectoryInfo Next()
        {
            return Wrap(iterator.Next());
        }

        public void Remove()
        {
            iterator.Remove();
        }

        System.IO.DirectoryInfo System.Collections.Generic.IEnumerator<System.IO.DirectoryInfo>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }

        private readonly IEnumerator<System.IO.DirectoryInfo> iterator;
        public AnonymousIEnumerator(IEnumerator<System.IO.DirectoryInfo> iterator)
        {
            this.iterator = iterator;
        }
    }

    public virtual int CompareTo(System.IO.DirectoryInfo other)
    {
        return @delegate.CompareTo(ToDelegate(other));
    }

    public override int GetHashCode()
    {
        return @delegate.GetHashCode();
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
        else if (!@delegate.Equals(other.@delegate))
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
    public static System.IO.DirectoryInfo Unwrap(System.IO.DirectoryInfo path)
    {
        return Unwrappable.UnwrapAll(path);
    }

    protected System.IO.DirectoryInfo Wrap(System.IO.DirectoryInfo other)
    {
        return fileSystem.parent.WrapPath(other);
    }

    /// <summary>
    /// Override this to customize the unboxing of Path from various operations
    /// </summary>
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
}