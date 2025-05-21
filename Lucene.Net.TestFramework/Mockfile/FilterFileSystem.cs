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
public class FilterFileSystem : FileSystem
{
    /// <summary>
    /// FileSystemProvider that created this FilterFileSystem
    /// </summary>
    protected readonly FilterFileSystemProvider parent;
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

    public virtual FilterFileSystemProvider Provider()
    {
        return parent;
    }

    public virtual void Dispose()
    {
        if (@delegate == FileSystems.GetDefault())
        {
            // you can't close the default provider!
            parent.OnClose();
        }
        else
        {
            using (FileSystem d = @delegate)
            {
                // avoid stupid compiler warning
                if (!(d != null))
                    Debug.Fail("d!=null");
                parent.OnClose();
            }
        }
    }

    public virtual bool IsOpen()
    {
        return @delegate.IsOpen();
    }

    public virtual bool IsReadOnly()
    {
        return @delegate.IsReadOnly();
    }

    public virtual string GetSeparator()
    {
        return @delegate.GetSeparator();
    }

    public virtual IEnumerable<System.IO.DirectoryInfo> GetRootDirectories()
    {
        IEnumerable<System.IO.DirectoryInfo> roots = @delegate.GetRootDirectories();
        return (() =>
        {
            IEnumerator<System.IO.DirectoryInfo> iterator = roots.GetEnumerator();
            return new AnonymousIEnumerator(this, iterator);
        });
    }

    private sealed class AnonymousIEnumerator : IEnumerator<System.IO.DirectoryInfo>
    {
        public bool HasNext()
        {
            return iterator.HasNext();
        }

        public System.IO.DirectoryInfo Next()
        {
            return this.pclass.parent.WrapPath(iterator.Next());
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

        private readonly FilterFileSystem pclass;
        private readonly IEnumerator<System.IO.DirectoryInfo> iterator;
        public AnonymousIEnumerator(FilterFileSystem pclass, IEnumerator<System.IO.DirectoryInfo> iterator)
        {
            this.pclass = pclass;
            this.iterator = iterator;
        }
    }

    public virtual IEnumerable<FileStore> GetFileStores()
    {
        IEnumerable<FileStore> fileStores = @delegate.GetFileStores();
        return (() =>
        {
            IEnumerator<FileStore> iterator = fileStores.GetEnumerator();
            return new AnonymousIEnumerator1(this, iterator);
        });
    }

    private sealed class AnonymousIEnumerator1 : IEnumerator<FileStore>
    {
        public bool HasNext()
        {
            return iterator.HasNext();
        }

        public FileStore Next()
        {
            return new FilterFileStore(iterator.Next(), this.pclass.parent.GetScheme());
        }

        public void Remove()
        {
            iterator.Remove();
        }

        System.FileStore System.Collections.Generic.IEnumerator<System.FileStore>.Current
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

        private readonly FilterFileSystem pclass;
        private readonly IEnumerator<FileStore> iterator;
        public AnonymousIEnumerator1(FilterFileSystem pclass, IEnumerator<FileStore> iterator)
        {
            this.pclass = pclass;
            this.iterator = iterator;
        }
    }

    public virtual HashSet<string> SupportedFileAttributeViews()
    {
        return @delegate.SupportedFileAttributeViews();
    }

    public virtual System.IO.DirectoryInfo GetPath(string first, params string[] more)
    {
        return parent.WrapPath(@delegate.GetPath(first, more));
    }

    public virtual PathMatcher GetPathMatcher(string syntaxAndPattern)
    {
        PathMatcher matcher = @delegate.GetPathMatcher(syntaxAndPattern);
        return ((path) =>
        {
            if (path is FilterPath)
            {
                return matcher.Matches(((FilterPath)(path)).@delegate);
            }

            return false;
        });
    }

    public virtual UserPrincipalLookupService GetUserPrincipalLookupService()
    {
        return @delegate.GetUserPrincipalLookupService();
    }

    public virtual WatchService NewWatchService()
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