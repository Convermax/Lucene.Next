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
public abstract class FilterFileStore : FileStore
{
    /// <summary>
    /// The underlying {@code FileStore} instance.
    /// </summary>
    protected readonly FileStore @delegate;
    /// <summary>
    /// URI scheme used for this instance.
    /// </summary>
    protected readonly string scheme;
    /// <summary>
    /// Construct a {@code FilterFileStore} based on the specified base store.
    /// </summary>
    /// <param name = "delegate">specified base store.</param>
    /// <param name = "scheme">URI scheme identifying this instance.</param>
    public FilterFileStore(FileStore @delegate, string scheme)
    {
        this.@delegate = Objects.RequireNonNull(@delegate);
        this.scheme = Objects.RequireNonNull(scheme);
    }

    public virtual string Name()
    {
        return @delegate.Name();
    }

    public virtual string Type()
    {
        return @delegate.Type();
    }

    public override string ToString()
    {
        return @delegate.ToString();
    }

    public virtual bool IsReadOnly()
    {
        return @delegate.IsReadOnly();
    }

    public virtual long GetTotalSpace()
    {
        return @delegate.GetTotalSpace();
    }

    public virtual long GetUsableSpace()
    {
        return @delegate.GetUsableSpace();
    }

    public virtual long GetUnallocatedSpace()
    {
        return @delegate.GetUnallocatedSpace();
    }

    public virtual bool SupportsFileAttributeView(Type type)
    {
        return @delegate.SupportsFileAttributeView(type);
    }

    public virtual bool SupportsFileAttributeView(string name)
    {
        return @delegate.SupportsFileAttributeView(name);
    }

    public virtual V GetFileStoreAttributeView<V>(Type type)
        where V : FileStoreAttributeView
    {
        return @delegate.GetFileStoreAttributeView(type);
    }

    public virtual object GetAttribute(string attribute)
    {
        return @delegate.GetAttribute(attribute);
    }
}