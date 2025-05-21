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
public abstract class BaseDirectory : Org.Apache.Lucene.Store.Directory
{
    protected volatile bool isOpen = true;
    /// <summary>
    /// Holds the LockFactory instance (implements locking for this Directory instance).
    /// </summary>
    protected readonly LockFactory lockFactory;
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

    public override Org.Apache.Lucene.Store.Lock ObtainLock(string name)
    {
        return lockFactory.ObtainLock(this, name);
    }

    protected override void EnsureOpen()
    {
        if (!isOpen)
        {
            throw new ObjectDisposedException("this Directory is closed");
        }
    }

    public override string ToString()
    {
        return base.ToString() + " lockFactory=" + lockFactory;
    }
}