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
public class FilterDirectoryStream : DirectoryStream<System.IO.DirectoryInfo>
{
    /// <summary>
    /// The underlying {@code DirectoryStream} instance.
    /// </summary>
    protected readonly DirectoryStream<System.IO.DirectoryInfo> @delegate;
    /// <summary>
    /// The underlying {@code FileSystem} instance.
    /// </summary>
    protected readonly FilterFileSystem fileSystem;
    /// <summary>
    /// Construct a {@code FilterDirectoryStream} based on the specified base stream.
    /// 
    /// <p>Note that base stream is closed if this stream is closed.
    /// </summary>
    /// <param name = "delegate">specified base stream.</param>
    public FilterDirectoryStream(DirectoryStream<System.IO.DirectoryInfo> @delegate, FilterFileSystem fileSystem)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
        this.fileSystem = Objects.RequireNonNull(fileSystem);
    }

    public virtual void Dispose()
    {
        @delegate.Dispose();
    }

    public virtual IEnumerator<System.IO.DirectoryInfo> GetEnumerator()
    {
        IEnumerator<System.IO.DirectoryInfo> delegateIterator = @delegate.GetEnumerator();
        return new AnonymousIEnumerator(this, delegateIterator);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<System.IO.DirectoryInfo>
    {
        public bool HasNext()
        {
            return delegateIterator.HasNext();
        }

        public System.IO.DirectoryInfo Next()
        {
            return this.pclass.fileSystem.parent.WrapPath(delegateIterator.Next());
        }

        public void Remove()
        {
            delegateIterator.Remove();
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

        private readonly FilterDirectoryStream pclass;
        private readonly IEnumerator<System.IO.DirectoryInfo> delegateIterator;
        public AnonymousIEnumerator(FilterDirectoryStream pclass, IEnumerator<System.IO.DirectoryInfo> delegateIterator)
        {
            this.pclass = pclass;
            this.delegateIterator = delegateIterator;
        }
    }
}