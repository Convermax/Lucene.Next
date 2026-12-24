namespace Lucene.Store;

/// <summary>
/// Base implementation for a concrete <see cref="Directory"/> that uses a <see cref="LockFactory"/> for locking.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class BaseDirectory : Directory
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

    public override Lock ObtainLock(string name)
    {
        return lockFactory.ObtainLock(this, name);
    }

    protected internal override void EnsureOpen()
    {
        if (!isOpen)
        {
            throw new ObjectDisposedException("this Directory is closed");
        }
    }

    public override void CopyFrom(Directory from, string src, string dest, IOContext context)
    {
        CopyThroughCreateOutput(from, src, dest, context);
    }

    public override string ToString()
    {
        return base.ToString() + " lockFactory=" + lockFactory;
    }
}
