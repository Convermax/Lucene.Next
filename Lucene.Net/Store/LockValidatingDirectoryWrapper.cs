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

namespace Org.Apache.Lucene.Store;
public sealed class LockValidatingDirectoryWrapper : FilterDirectory
{
    private readonly Org.Apache.Lucene.Store.Lock writeLock;
    public LockValidatingDirectoryWrapper(Org.Apache.Lucene.Store.Directory @in, Org.Apache.Lucene.Store.Lock writeLock) : base(@in)
    {
        this.writeLock = writeLock;
    }

    public override void DeleteFile(string name)
    {
        writeLock.EnsureValid();
        @in.DeleteFile(name);
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        writeLock.EnsureValid();
        return @in.CreateOutput(name, context);
    }

    public override void CopyFrom(Org.Apache.Lucene.Store.Directory from, string src, string dest, Org.Apache.Lucene.Store.IOContext context)
    {
        writeLock.EnsureValid();
        @in.CopyFrom(from, src, dest, context);
    }

    public override void Rename(string source, string dest)
    {
        writeLock.EnsureValid();
        @in.Rename(source, dest);
    }

    public override void SyncMetaData()
    {
        writeLock.EnsureValid();
        @in.SyncMetaData();
    }

    public override void Sync(Collection<string> names)
    {
        writeLock.EnsureValid();
        @in.Sync(names);
    }
}