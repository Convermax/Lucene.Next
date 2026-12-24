namespace Lucene.Store;

public abstract class FilterDirectory : Directory
{
    /// <summary>
    /// Get the wrapped instance by <code>dir</code> as long as this reader is an instance of {@link
    /// FilterDirectory}.
    /// </summary>
    public static Directory Unwrap(Directory dir)
    {
        while (dir is FilterDirectory fd)
        {
            dir = fd.@in;
        }

        return dir;
    }

    protected readonly Directory @in;
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected FilterDirectory(Directory @in)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Return the wrapped {@link Directory}.
    /// </summary>
    public Directory GetDelegate()
    {
        return @in;
    }

    public override string[] ListAll()
    {
        return @in.ListAll();
    }

    public override void DeleteFile(string name)
    {
        @in.DeleteFile(name);
    }

    public override long FileLength(string name)
    {
        return @in.FileLength(name);
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        return @in.CreateOutput(name, context);
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
    {
        return @in.CreateTempOutput(prefix, suffix, context);
    }

    public override void Sync(ICollection<string> names)
    {
        @in.Sync(names);
    }

    public override void Rename(string source, string dest)
    {
        @in.Rename(source, dest);
    }

    public override void SyncMetaData()
    {
        @in.SyncMetaData();
    }

    public override IndexInput OpenInput(string name, IOContext context)
    {
        return @in.OpenInput(name, context);
    }

    public override Lock ObtainLock(string name)
    {
        return @in.ObtainLock(name);
    }

    public override void Dispose()
    {
        @in.Dispose();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
    }

    /// <summary>
    /// Not delegated to {@link #in}: routes through {@link #createOutput} so per-file bookkeeping
    /// there covers copied files too. Subclasses that don't override {@link #createOutput} and want an
    /// optimized copy (e.g. {@code HardlinkCopyDirectoryWrapper}) may override to delegate: {@code
    /// in.copyFrom(from, src, dest, context)}.
    /// </summary>
    public override void CopyFrom(Directory from, string src, string dest, IOContext context)
    {
        CopyThroughCreateOutput(from, src, dest, context);
    }

    public override ISet<string> GetPendingDeletions()
    {
        return @in.GetPendingDeletions();
    }

    public override void EnsureOpen()
    {
        @in.EnsureOpen();
    }
}
