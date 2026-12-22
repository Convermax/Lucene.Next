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
public sealed class VerifyingLockFactory : LockFactory
{
    public static readonly int MSG_LOCK_RELEASED = 0;
    public static readonly int MSG_LOCK_ACQUIRED = 1;
    internal readonly LockFactory lf;
    internal readonly System.IO.Stream @in;
    internal readonly System.IO.Stream @out;
    private class CheckedLock : Lucene.Store.Lock
    {
        private readonly Lucene.Store.Lock @lock;
        public CheckedLock(Lucene.Store.Lock @lock, VerifyingLockFactory pclass)
        {
            this.pclass = pclass;
            this.@lock = @lock;
            Verify((byte)(MSG_LOCK_ACQUIRED));
        }

        public override void EnsureValid()
        {
            @lock.EnsureValid();
        }

        public override void Dispose()
        {
            using (Lucene.Store.Lock l = @lock)
            {
                l.EnsureValid();
                Verify((byte)(MSG_LOCK_RELEASED));
            }
        }

        private void Verify(byte message)
        {
            this.pclass.@out.WriteByte(message);
            this.pclass.@out.Flush();
            int ret = this.pclass.@in.Read();
            if (ret < 0)
            {
                throw new InvalidOperationException("Lock server died because of locking error.");
            }

            if (ret != message)
            {
                throw new System.IO.IOException("Protocol violation.");
            }
        }

        private readonly VerifyingLockFactory pclass;
    }

    /// <summary>
    /// </summary>
    /// <param name = "lf">the LockFactory that we are testing</param>
    /// <param name = "in">the socket's input to {@link LockVerifyServer}</param>
    /// <param name = "out">the socket's output to {@link LockVerifyServer}</param>
    public VerifyingLockFactory(LockFactory lf, System.IO.Stream @in, System.IO.Stream @out)
    {
        this.lf = lf;
        this.@in = @in;
        this.@out = @out;
    }

    public override Lucene.Store.Lock ObtainLock(Lucene.Store.Directory dir, string lockName)
    {
        return new CheckedLock(lf.ObtainLock(dir, lockName), this);
    }
}