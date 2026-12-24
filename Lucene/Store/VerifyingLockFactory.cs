namespace Lucene.Store;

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
            Verify((byte)(MSG_LOCK_ACQUIRED));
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
                throw new IOException("Protocol violation.");
            }
        }

        private readonly VerifyingLockFactory pclass;
    }

    /// <summary>
    /// </summary>
    /// <param name = "lf">the LockFactory that we are testing</param>
    /// <param name = "in">the socket's input to {@link LockVerifyServer}</param>
    /// <param name = "out">the socket's output to {@link LockVerifyServer}</param>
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
