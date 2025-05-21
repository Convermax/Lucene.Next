using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs;
public abstract class CompoundDirectory : Org.Apache.Lucene.Store.Directory
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected CompoundDirectory()
    {
    }

    /// <summary>
    /// Checks consistency of this directory.
    /// 
    /// <p>Note that this may be costly in terms of I/O, e.g. may involve computing a checksum value
    /// against large data files.
    /// </summary>
    public abstract void CheckIntegrity();
    /// <summary>
    /// Not implemented
    /// </summary>
    /// <exception cref = "UnsupportedOperationException">always: not supported by CFS</exception>
    public override void DeleteFile(string name)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Not implemented
    /// </summary>
    /// <exception cref = "UnsupportedOperationException">always: not supported by CFS</exception>
    public override void Rename(string from, string to)
    {
        throw new NotSupportedException();
    }

    public override void SyncMetaData()
    {
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        throw new NotSupportedException();
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Org.Apache.Lucene.Store.IOContext context)
    {
        throw new NotSupportedException();
    }

    public override void Sync(Collection<string> names)
    {
        throw new NotSupportedException();
    }

    public override Org.Apache.Lucene.Store.Lock ObtainLock(string name)
    {
        throw new NotSupportedException();
    }
}