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
public abstract class FSLockFactory : LockFactory
{
    /// <summary>
    /// Returns the default locking implementation for this platform. This method currently returns
    /// always {@link NativeFSLockFactory}.
    /// </summary>
    public static FSLockFactory GetDefault()
    {
        return NativeFSLockFactory.INSTANCE;
    }

    public override Org.Apache.Lucene.Store.Lock ObtainLock(Org.Apache.Lucene.Store.Directory dir, string lockName)
    {
        if (!(dir is FSDirectory))
        {
            throw new NotSupportedException(GetType().GetSimpleName() + " can only be used with FSDirectory subclasses, got: " + dir);
        }

        return ObtainFSLock((FSDirectory)(dir), lockName);
    }

    /// <summary>
    /// Implement this method to obtain a lock for a FSDirectory instance.
    /// </summary>
    /// <exception cref = "IOException">if the lock could not be obtained.</exception>
    protected abstract Org.Apache.Lucene.Store.Lock ObtainFSLock(FSDirectory dir, string lockName);
}