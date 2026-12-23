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

namespace Lucene.Store;
public abstract class FilterDirectory : Lucene.Store.Directory
{
    /// <summary>
    /// Get the wrapped instance by <code>dir</code> as long as this reader is an instance of {@link
    /// FilterDirectory}.
    /// </summary>
    public static Lucene.Store.Directory Unwrap(Lucene.Store.Directory dir)
    {
        while (dir is FilterDirectory fd)
        {
            dir = fd.@in;
        }

        return dir;
    }

    protected readonly Lucene.Store.Directory @in;
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected FilterDirectory(Lucene.Store.Directory @in)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Return the wrapped {@link Directory}.
    /// </summary>
    public Lucene.Store.Directory GetDelegate()
    {
        return @in;
    }

    public override string[] ListAll()
    {
        return @in.ListAll();
    }

    public override void DeleteFile(string name)
    {
        @in.DeleteFile(name);
    }

    public override long FileLength(string name)
    {
        return @in.FileLength(name);
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        return @in.CreateOutput(name, context);
    }

    public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
    {
        return @in.CreateTempOutput(prefix, suffix, context);
    }

    public override void Sync(ICollection<string> names)
    {
        @in.Sync(names);
    }

    public override void Rename(string source, string dest)
    {
        @in.Rename(source, dest);
    }

    public override void SyncMetaData()
    {
        @in.SyncMetaData();
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        return @in.OpenInput(name, context);
    }

    public override Lucene.Store.Lock ObtainLock(string name)
    {
        return @in.ObtainLock(name);
    }

    public override void Dispose()
    {
        @in.Dispose();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
    }

    /// <summary>
    /// Not delegated to {@link #in}: routes through {@link #createOutput} so per-file bookkeeping
    /// there covers copied files too. Subclasses that don't override {@link #createOutput} and want an
    /// optimized copy (e.g. {@code HardlinkCopyDirectoryWrapper}) may override to delegate: {@code
    /// in.copyFrom(from, src, dest, context)}.
    /// </summary>

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
    {
        CopyThroughCreateOutput(from, src, dest, context);
    }

    public override ISet<string> GetPendingDeletions()
    {
        return @in.GetPendingDeletions();
    }

    public override void EnsureOpen()
    {
        @in.EnsureOpen();
    }
}