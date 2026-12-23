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
public abstract class BaseDirectory : Lucene.Store.Directory
{
    internal volatile bool isOpen = true;
    /// <summary>
    /// Holds the LockFactory instance (implements locking for this Directory instance).
    /// </summary>
    internal readonly LockFactory lockFactory;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected BaseDirectory(LockFactory lockFactory) : base()
    {
        if (lockFactory == null)
        {
            throw new NullReferenceException("LockFactory must not be null, use an explicit instance!");
        }

        this.lockFactory = lockFactory;
    }

    public override Lucene.Store.Lock ObtainLock(string name)
    {
        return lockFactory.ObtainLock(this, name);
    }

    public override void EnsureOpen()
    {
        if (!isOpen)
        {
            throw new ObjectDisposedException("this Directory is closed");
        }
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, IOContext context)
    {
        CopyThroughCreateOutput(from, src, dest, context);
    }

    public override string ToString()
    {
        return base.ToString() + " lockFactory=" + lockFactory;
    }
}