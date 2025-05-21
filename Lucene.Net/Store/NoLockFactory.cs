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
public sealed class NoLockFactory : LockFactory
{
    /// <summary>
    /// The singleton
    /// </summary>
    public static readonly NoLockFactory INSTANCE = new NoLockFactory();
    // visible for AssertingLock!
    internal static readonly NoLock SINGLETON_LOCK = new NoLock();
    private NoLockFactory()
    {
    }

    public override Org.Apache.Lucene.Store.Lock ObtainLock(Org.Apache.Lucene.Store.Directory dir, string lockName)
    {
        return SINGLETON_LOCK;
    }

    private class NoLock : Org.Apache.Lucene.Store.Lock
    {
        public override void Dispose()
        {
        }

        public override void EnsureValid()
        {
        }

        public override string ToString()
        {
            return "NoLock";
        }
    }
}