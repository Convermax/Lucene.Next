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

    public override FilterFileSystemProvider Provider()
    {
        return parent;
    }

    public override void Dispose()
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
                if (Asserts.Enabled && !(d != null))
                    throw new InvalidOperationException("d!=null");
                parent.OnClose();
            }
        }
    }

    public override bool IsOpen()
    {
        return @delegate.IsOpen();
    }

    public override bool IsReadOnly()
    {
        return @delegate.IsReadOnly();
    }

    public override string GetSeparator()
    {
        return @delegate.GetSeparator();
    }

    public override IEnumerable<FileSystemInfo> GetRootDirectories()
    {
        IEnumerable<FileSystemInfo> roots = @delegate.GetRootDirectories();
        return WrapperUtils.Create(() =>
        {
            IEnumerator<FileSystemInfo> iterator = roots.GetEnumerator();
            return new AnonymousIEnumerator(this, iterator);
        });
    }

    private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<FileSystemInfo>, IEnumerator<FileSystemInfo>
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

    public override IEnumerable<FileStore> GetFileStores()
    {
        IEnumerable<FileStore> fileStores = @delegate.GetFileStores();
        return WrapperUtils.Create(() =>
        {
            IEnumerator<FileStore> iterator = fileStores.GetEnumerator();
            return new AnonymousIEnumerator1(this, iterator);
        });
    }

    private sealed class AnonymousIEnumerator1 : Java2CSAdapterIterator<FileStore>, IEnumerator<FileStore>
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

    public override HashSet<string> SupportedFileAttributeViews()
    {
        return @delegate.SupportedFileAttributeViews();
    }

    public override System.IO.FileSystemInfo GetPath(string first, params string[] more)
    {
        return parent.WrapPath(@delegate.GetPath(first, more));
    }

    public override PathMatcher GetPathMatcher(string syntaxAndPattern)
    {
        PathMatcher matcher = @delegate.GetPathMatcher(syntaxAndPattern);
        return ((path) =>
        {
            if (path is FilterPath)
            {
                return matcher(((FilterPath)(path)).@delegate);
            }

            return false;
        });
    }

    public override UserPrincipalLookupService GetUserPrincipalLookupService()
    {
        return @delegate.GetUserPrincipalLookupService();
    }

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