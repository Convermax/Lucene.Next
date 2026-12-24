namespace Lucene.Store;

/// <summary>
/// A <see cref="LockFactory"/> that wraps another <see cref="LockFactory"/> and verifies that each lock
/// obtain/release is "correct" (never results in two processes holding the lock at the same time).
/// It does this by contacting an external server (<c>LockVerifyServer</c>) to assert that at most
/// one process holds the lock at a time. To use this, you should also run <c>LockVerifyServer</c>
/// on the host and port matching what you pass to the constructor.
/// </summary>
/// <remarks>
/// <para>See <c>LockVerifyServer</c></para>
/// <para>See <c>LockStressTest</c></para>
/// </remarks>
public sealed class VerifyingLockFactory : LockFactory
{
    public static readonly int MSG_LOCK_RELEASED = 0;
    public static readonly int MSG_LOCK_ACQUIRED = 1;
    internal readonly LockFactory lf;
    internal readonly Stream @in;
    internal readonly Stream @out;
    private class CheckedLock : Lock
    {
        private readonly Lock @lock;
        public CheckedLock(Lock @lock, VerifyingLockFactory pclass)
        {
            this.pclass = pclass;
            this.@lock = @lock;
            Verify((byte)MSG_LOCK_ACQUIRED);
        }

        public override void EnsureValid()
        {
            @lock.EnsureValid();
        }

        public override void Dispose()
        {
            using (Lock l = @lock)
            {
                l.EnsureValid();
                Verify((byte)MSG_LOCK_RELEASED);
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
                throw new IOException("Protocol violation.");
            }
        }

        private readonly VerifyingLockFactory pclass;
    }

    /// <param name="lf">the LockFactory that we are testing</param>
    /// <param name="in">the socket's input to <c>LockVerifyServer</c></param>
    /// <param name="out">the socket's output to <c>LockVerifyServer</c></param>
    public VerifyingLockFactory(LockFactory lf, Stream @in, Stream @out)
    {
        this.lf = lf;
        this.@in = @in;
        this.@out = @out;
    }

    public override Lock ObtainLock(Directory dir, string lockName)
    {
        return new CheckedLock(lf.ObtainLock(dir, lockName), this);
    }
}
